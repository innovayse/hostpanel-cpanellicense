using System.Net;
using System.Text;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Domain.Exceptions;
using Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CpanelLicense.Infrastructure;

/// <summary>
/// Sends one call on the client the host's transport provides and reads its answer, within the limits of
/// <see cref="Manage2Limits"/>, which <see cref="PluginHttp"/> keeps: a deadline for the headers and again for the body,
/// and a size for the body. A success is the JSON the caller asked for. The only error answers that are outcomes are
/// HTTP 401 and 403, a refusal of the credentials; everything else (a rate limit, a server error, any other client
/// error, a redirect, an answer from another address, a body that is not JSON, an answer that is too large or too slow,
/// a platform that cannot be reached) is thrown as a <see cref="Manage2ApiException"/> that has a kind and no inner
/// exception, because the message of a transport fault holds the host and the port. It logs the label of the call and the
/// HTTP status, and nothing the platform said.
/// </summary>
internal sealed class Manage2Sender
{
    /// <summary>
    /// The media type the plugin asks the platform to answer in.
    /// </summary>
    private const string JsonMediaType = "application/json";

    /// <summary>
    /// The media type of the form body a change is sent in.
    /// </summary>
    private const string FormMediaType = "application/x-www-form-urlencoded";

    /// <summary>
    /// The client from the host's transport; the host owns its connection pool.
    /// </summary>
    private readonly HttpClient _client;

    /// <summary>
    /// Sends a request under a deadline and reads a body up to a limit.
    /// </summary>
    private readonly PluginHttp _http;

    /// <summary>
    /// Where the API answers and the credentials the requests are signed with.
    /// </summary>
    private readonly Manage2Endpoint _endpoint;

    /// <summary>
    /// Structured logger; it never receives the credentials, an address of a call or the platform's text.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// How much of an answer is read and for how long.
    /// </summary>
    private readonly Manage2Limits _limits;

    /// <summary>
    /// Initializes the sender.
    /// </summary>
    /// <param name="http">The client created by the host's transport for this operation.</param>
    /// <param name="endpoint">Where the API answers and the credentials to sign with.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="limits">How much of an answer is read and for how long.</param>
    /// <param name="time">The clock the deadline of a call is measured on.</param>
    public Manage2Sender(HttpClient http, Manage2Endpoint endpoint, ILogger logger, Manage2Limits limits, TimeProvider time)
    {
        _client = http;
        _http = new PluginHttp(time);
        _endpoint = endpoint;
        _logger = logger;
        _limits = limits;
    }

    /// <summary>
    /// Sends a call and reads the JSON it answers.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The answer, or the refusal of the credentials.</returns>
    /// <exception cref="Manage2ApiException">The platform answered something that leaves the outcome unknown.</exception>
    public async Task<Manage2Result<Manage2Reply>> SendAsync(Manage2Call call, CancellationToken ct)
    {
        using var message = BuildMessage(call);
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(_client, message, _limits.Deadline, ct);
        }
        catch (PluginHttpException exception)
        {
            throw Translate(call, null, exception);
        }

        using (response)
        {
            try
            {
                RequireApiAnswer(call, response);
                var bytes = await _http.ReadBoundedAsync(response, _limits.MaxBodyBytes, _limits.Deadline, ct);
                return Classify(call, response, Encoding.UTF8.GetString(bytes));
            }
            catch (PluginHttpException exception)
            {
                throw Translate(call, response.StatusCode, exception);
            }
        }
    }

    /// <summary>
    /// Names the kind of an HTTP error status that is not a refusal of the credentials.
    /// </summary>
    /// <param name="status">The status.</param>
    /// <returns>The kind.</returns>
    private static Manage2FailureKind KindOf(HttpStatusCode status)
    {
        if (status == HttpStatusCode.TooManyRequests)
        {
            return Manage2FailureKind.RateLimited;
        }

        return (int)status >= (int)HttpStatusCode.InternalServerError
            ? Manage2FailureKind.ServerError
            : Manage2FailureKind.Unexpected;
    }

    /// <summary>
    /// Parses the JSON of a successful answer.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="status">The HTTP status.</param>
    /// <param name="text">The body.</param>
    /// <returns>The reply.</returns>
    /// <exception cref="Manage2ApiException">The body is not a JSON object.</exception>
    private static Manage2Reply Parse(Manage2Call call, HttpStatusCode status, string text)
    {
        try
        {
            using var document = JsonDocument.Parse(text);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new Manage2ApiException(Manage2FailureKind.Unexpected, call.Operation, status, "the answer is not a JSON object");
            }

            return new Manage2Reply(document.RootElement.Clone());
        }
        catch (JsonException)
        {
            throw new Manage2ApiException(Manage2FailureKind.Unexpected, call.Operation, status, "the answer is not JSON");
        }
    }

    /// <summary>
    /// Turns a fault of the HTTP helper into the plugin's own exception. This is the one place the faults are mapped.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/> when no answer had arrived.</param>
    /// <param name="exception">The fault; it holds no address, and nothing of it is logged.</param>
    /// <returns>The exception to throw.</returns>
    private static Manage2ApiException Translate(Manage2Call call, HttpStatusCode? status, PluginHttpException exception)
    {
        switch (exception.Fault)
        {
            case PluginHttpFault.TooLarge:
                return Refuse(call, status, "the answer is larger than the plugin reads");
            case PluginHttpFault.UnexpectedHost:
                return Refuse(call, status, "the answer did not come from the platform's address");
            case PluginHttpFault.TimedOut:
                return new Manage2ApiException(Manage2FailureKind.TimedOut, call.Operation, "the platform did not answer within the deadline");
            case PluginHttpFault.Transport:
                return new Manage2ApiException(Manage2FailureKind.Unreachable, call.Operation, "the platform could not be reached");
            default:
                throw new InvalidOperationException("Unknown HTTP fault.");
        }
    }

    /// <summary>
    /// Builds the exception for a fault that concerns an answer, naming its HTTP status when there is one.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <param name="status">The HTTP status, or <see langword="null"/>.</param>
    /// <param name="problem">The short problem.</param>
    /// <returns>The exception.</returns>
    private static Manage2ApiException Refuse(Manage2Call call, HttpStatusCode? status, string problem)
    {
        return status is { } code
            ? new Manage2ApiException(Manage2FailureKind.Unexpected, call.Operation, code, problem)
            : new Manage2ApiException(Manage2FailureKind.Unexpected, call.Operation, problem);
    }

    /// <summary>
    /// Makes sure an answer is not a redirect and came from the API's own address. The transport the host provides may
    /// follow redirects, so the address the answer finally came from is checked, and a redirect that was not followed
    /// leaves the outcome unknown.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <exception cref="Manage2ApiException">The answer is a redirect.</exception>
    /// <exception cref="PluginHttpException">The answer came from another address.</exception>
    private void RequireApiAnswer(Manage2Call call, HttpResponseMessage response)
    {
        if (response.StatusCode is >= HttpStatusCode.MultipleChoices and < HttpStatusCode.BadRequest)
        {
            throw new Manage2ApiException(Manage2FailureKind.Unexpected, call.Operation, response.StatusCode, "the platform answered with a redirect");
        }

        PluginHttp.EnsureFinalHost(response, _endpoint.BaseAddress);
    }

    /// <summary>
    /// Classifies an answer that came from the API: a success, a refusal of the credentials, or an unknown outcome.
    /// </summary>
    /// <param name="call">The call it answers.</param>
    /// <param name="response">The answer, whose headers have been read.</param>
    /// <param name="text">The body.</param>
    /// <returns>The reply of a success, or the refusal of the credentials.</returns>
    /// <exception cref="Manage2ApiException">The answer is neither.</exception>
    private Manage2Result<Manage2Reply> Classify(Manage2Call call, HttpResponseMessage response, string text)
    {
        if (response.IsSuccessStatusCode)
        {
            return Manage2Result<Manage2Reply>.Accept(Parse(call, response.StatusCode, text));
        }

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            _logger.LogWarning("Manage2 {Operation} was refused (HTTP {Status}).", call.Operation, (int)response.StatusCode);
            return Manage2Result<Manage2Reply>.Fail(Manage2Failure.AccessDenied);
        }

        throw new Manage2ApiException(KindOf(response.StatusCode), call.Operation, response.StatusCode, "unexpected answer");
    }

    /// <summary>
    /// Builds the request of a call, signed with the credentials and asking for JSON.
    /// </summary>
    /// <param name="call">The call.</param>
    /// <returns>The request.</returns>
    private HttpRequestMessage BuildMessage(Manage2Call call)
    {
        var parameters = call.Parameters
            .Append(new KeyValuePair<string, string>(Manage2Query.Output, Manage2Query.OutputJson))
            .ToList();
        var isRead = call.Method == HttpMethod.Get;
        var query = isRead ? parameters : new List<KeyValuePair<string, string>>();
        var message = new HttpRequestMessage(call.Method, _endpoint.Resolve(call.Path, query));
        message.Headers.Authorization = _endpoint.Authorization();
        message.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue(JsonMediaType));
        if (!isRead)
        {
            message.Content = new StringContent(Manage2Endpoint.Encode(parameters), Encoding.UTF8, FormMediaType);
        }

        return message;
    }
}
