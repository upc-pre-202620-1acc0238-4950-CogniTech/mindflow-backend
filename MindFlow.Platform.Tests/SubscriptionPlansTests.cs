using Microsoft.Extensions.Configuration;
using Mindflow_backend.Subscriptions.Domain.Entities;
using Mindflow_backend.Subscriptions.Domain.Services;
using Xunit;

namespace MindFlow.Platform.Tests;

public class SubscriptionPlansTests
{
    private static IConfiguration Config(string? secret, string? price) =>
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Stripe:SecretKey"] = secret,
            ["Stripe:PremiumPriceId"] = price
        }).Build();

    [Fact]
    public void AccountWithoutSubscriptionIsPremium()
    {
        Assert.Equal(SubscriptionPlans.Premium, SubscriptionPlans.Effective(null));
        Assert.True(SubscriptionPlans.IsPremium(null));
    }

    [Fact]
    public void NewSubscriptionRowDefaultsToPremium()
    {
        var subscription = new Subscription { UserId = 1 };

        Assert.Equal(SubscriptionPlans.Premium, subscription.Plan);
        Assert.True(SubscriptionPlans.IsPremium(subscription));
    }

    [Theory]
    [InlineData("freemium")]
    [InlineData("Freemium")]
    [InlineData(" FREEMIUM ")]
    public void OnlyAFreemiumSubscriptionIsFreemium(string plan)
    {
        var subscription = new Subscription { UserId = 1, Plan = plan };

        Assert.Equal(SubscriptionPlans.Freemium, SubscriptionPlans.Effective(subscription));
        Assert.False(SubscriptionPlans.IsPremium(subscription));
    }

    [Theory]
    [InlineData("premium", "premium")]
    [InlineData("Freemium", "freemium")]
    [InlineData("  PREMIUM ", "premium")]
    public void ValidPlansAreNormalized(string input, string expected)
    {
        Assert.True(SubscriptionPlans.TryNormalize(input, out var plan));
        Assert.Equal(expected, plan);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("gold")]
    public void InvalidPlansAreRejected(string? input)
    {
        Assert.False(SubscriptionPlans.TryNormalize(input, out var plan));
        Assert.Equal(string.Empty, plan);
    }

    [Fact]
    public void GoingDownToFreemiumAlwaysAppliesRightAway()
    {
        Assert.Equal(PlanChangeDecision.Apply,
            SubscriptionPlans.DecideChange(SubscriptionPlans.Premium, SubscriptionPlans.Freemium, checkoutConfigured: true));
        Assert.Equal(PlanChangeDecision.Apply,
            SubscriptionPlans.DecideChange(SubscriptionPlans.Premium, SubscriptionPlans.Freemium, checkoutConfigured: false));
    }

    [Fact]
    public void GoingBackToPremiumRequiresPaymentWhenStripeIsConfigured()
    {
        Assert.Equal(PlanChangeDecision.CheckoutRequired,
            SubscriptionPlans.DecideChange(SubscriptionPlans.Freemium, SubscriptionPlans.Premium, checkoutConfigured: true));
    }

    [Fact]
    public void GoingBackToPremiumIsDirectWhenStripeIsNotConfigured()
    {
        Assert.Equal(PlanChangeDecision.Apply,
            SubscriptionPlans.DecideChange(SubscriptionPlans.Freemium, SubscriptionPlans.Premium, checkoutConfigured: false));
    }

    [Theory]
    [InlineData("premium", true)]
    [InlineData("freemium", false)]
    public void RequestingTheCurrentPlanChangesNothing(string plan, bool checkoutConfigured)
    {
        Assert.Equal(PlanChangeDecision.AlreadyOnPlan, SubscriptionPlans.DecideChange(plan, plan, checkoutConfigured));
    }

    [Theory]
    [InlineData("sk_test_x", "price_x", true)]
    [InlineData("sk_test_x", "", false)]
    [InlineData("", "price_x", false)]
    [InlineData(null, null, false)]
    public void CheckoutNeedsBothTheSecretKeyAndThePrice(string? secret, string? price, bool expected)
    {
        Assert.Equal(expected, SubscriptionPlans.CheckoutConfigured(Config(secret, price)));
    }
}
