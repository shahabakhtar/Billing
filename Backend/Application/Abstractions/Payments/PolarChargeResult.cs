namespace Billing.Application.Abstractions;

/// <summary>Result of charging a saved card. A decline or a missing Polar flag is a result so the caller can email the customer.</summary>
public sealed record PolarChargeResult(bool Succeeded, bool RequiresAction, bool GatewayFlagMissing, string? ActionUrl);
