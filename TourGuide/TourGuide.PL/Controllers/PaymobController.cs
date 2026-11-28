using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TourGuide.BLL.Common;
using TourGuide.BLL.Services.Interfaces;

namespace TourGuide.PL.Controllers;

public class PaymobController : Controller
{
    private readonly IPaymobWebhookService _webhook;

    public PaymobController(IPaymobWebhookService webhook) => _webhook = webhook;

    // Called by Paymob, not by a browser. The HMAC check replaces the anti-forgery token.
    [HttpPost]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Webhook([FromBody] JsonElement body, [FromQuery] string? hmac, CancellationToken ct)
    {
        var result = await _webhook.HandleAsync(body, hmac, ct);
        if (result.Succeeded)
            return Ok();

        return result.ErrorCode == ErrorCodes.Forbidden ? Unauthorized() : StatusCode(500);
    }
}