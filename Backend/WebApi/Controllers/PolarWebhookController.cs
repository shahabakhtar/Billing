using Billing.Application.Services;
using Billing.Infrastructure.Injectors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.Json.Nodes;

namespace Billing.WebApi.Controllers;

/// <summary>
/// Receives Polar webhook events (Standard Webhooks). No auth — signature is verified against the webhook secret.
/// </summary>
[ApiController]
[Route("api/webhooks/polar")]
[AllowAnonymous]
public class PolarWebhookController : BaseController
{
    private readonly PolarWebhookService _webhook;

    public PolarWebhookController(PolarWebhookService webhook, ControllerInjector controllerInjector)
        : base(controllerInjector)
    {
        _webhook = webhook;
    }

    [HttpPost]
    public async Task<IActionResult> Receive(CancellationToken cancellationToken)
    {
        Request.EnableBuffering();
        using var reader = new StreamReader(Request.Body, leaveOpen: true);
        var rawBody = await reader.ReadToEndAsync(cancellationToken);
        Request.Body.Position = 0;

        var webhookId = Request.Headers["webhook-id"].ToString();
        var webhookTimestamp = Request.Headers["webhook-timestamp"].ToString();
        var webhookSignature = Request.Headers["webhook-signature"].ToString();

        if (!_webhook.VerifySignature(webhookId, webhookTimestamp, webhookSignature, rawBody))
            return Unauthorized();

        var root = JsonNode.Parse(rawBody);
        var eventType = root?["type"]?.GetValue<string>() ?? string.Empty;
        var externalEventId = webhookId;

        await _webhook.ProcessAsync(externalEventId, eventType, rawBody, cancellationToken);
        return Ok();
    }
}
