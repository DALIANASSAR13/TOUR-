namespace TourGuide.BLL.DTOs.Payment;

public record GatewayResult(bool Succeeded, string TransactionReference, string? Error = null);