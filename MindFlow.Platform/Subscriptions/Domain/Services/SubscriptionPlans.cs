using Mindflow_backend.Subscriptions.Domain.Entities;

namespace Mindflow_backend.Subscriptions.Domain.Services;

/// <summary>What the server must do when a user asks to switch plans.</summary>
public enum PlanChangeDecision
{
    /// <summary>The user is already on the requested plan; nothing changes.</summary>
    AlreadyOnPlan,

    /// <summary>The switch can be applied right away (always the case for going down to freemium).</summary>
    Apply,

    /// <summary>Going up to premium needs a confirmed Stripe payment first.</summary>
    CheckoutRequired
}

/// <summary>
///     Plan rules in one place. Every account is premium by default (including accounts that
///     have no subscription row yet); a user only becomes freemium by asking for it, and only
///     returns to premium through Stripe when the payment gateway is configured.
/// </summary>
public static class SubscriptionPlans
{
    public const string Freemium = "freemium";
    public const string Premium = "premium";

    /// <summary>Plan that applies to the user: premium unless the subscription says freemium.</summary>
    public static string Effective(Subscription? subscription) =>
        subscription is not null && string.Equals(subscription.Plan?.Trim(), Freemium, StringComparison.OrdinalIgnoreCase)
            ? Freemium
            : Premium;

    public static bool IsPremium(Subscription? subscription) => Effective(subscription) == Premium;

    /// <summary>Accepts "freemium" or "premium" in any casing and returns the canonical value.</summary>
    public static bool TryNormalize(string? plan, out string normalized)
    {
        var value = plan?.Trim().ToLowerInvariant();
        normalized = value is Freemium or Premium ? value : string.Empty;
        return normalized.Length > 0;
    }

    /// <summary>The Stripe checkout can be used only when its secret key and premium price are configured.</summary>
    public static bool CheckoutConfigured(IConfiguration configuration) =>
        !string.IsNullOrWhiteSpace(configuration["Stripe:SecretKey"])
        && !string.IsNullOrWhiteSpace(configuration["Stripe:PremiumPriceId"]);

    public static PlanChangeDecision DecideChange(string currentPlan, string requestedPlan, bool checkoutConfigured)
    {
        if (string.Equals(currentPlan, requestedPlan, StringComparison.Ordinal))
            return PlanChangeDecision.AlreadyOnPlan;

        if (requestedPlan == Premium && checkoutConfigured)
            return PlanChangeDecision.CheckoutRequired;

        return PlanChangeDecision.Apply;
    }
}
