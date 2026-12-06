using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Reminders.Core.Integrations;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Services;
using Reminders.Core.Utils;

namespace Reminders.Core.Tests.Services;

public class ChannelBindingServiceTests
{
    private static readonly DateTime UtcNow = new(2025, 1, 15, 10, 0, 0, DateTimeKind.Utc);
    private static readonly ChannelBindingRequest Request = new(
        ChannelType.Telegram, "-123456789", "Тестовый чат", "binding-code"
    );

    private readonly IChannelRepository channelRepository = Substitute.For<IChannelRepository>();
    private readonly ChannelBindingService bindingService;

    public ChannelBindingServiceTests()
    {
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(UtcNow));
        bindingService = new ChannelBindingService(channelRepository, timeProvider);
    }

    [Fact]
    public async Task StagesTargetAndMarksCodeUsedWhenBindingIsValid()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var binding = SetUpBinding(cancellationToken);
        var stagedTargets = new List<ChannelTarget>();

        channelRepository.TargetExistsAsync(Request.Type, Request.Address, cancellationToken)
            .Returns(false);
        channelRepository
            .When(repository => repository.AddTarget(Arg.Any<ChannelTarget>()))
            .Do(call => stagedTargets.Add(call.Arg<ChannelTarget>()));

        var bound = await bindingService.TryBindAsync(Request, cancellationToken);

        Assert.True(bound);
        Assert.Equal(UtcNow, binding.UsedAt);
        var target = Assert.Single(stagedTargets);
        Assert.NotEqual(Guid.Empty, target.Id);
        Assert.Equal(binding.TeamId, target.TeamId);
        Assert.Equal(Request.Type, target.Type);
        Assert.Equal(Request.Address, target.Address);
        Assert.Equal(Request.Title, target.Title);
        Assert.Equal(UtcNow, target.CreatedAt);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public async Task RejectsCodeAtOrAfterItsExpiry(int expiryOffsetMinutes)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var binding = SetUpBinding(cancellationToken);
        binding.ExpiresAt = UtcNow.AddMinutes(expiryOffsetMinutes);

        var bound = await bindingService.TryBindAsync(Request, cancellationToken);

        Assert.False(bound);
        Assert.Null(binding.UsedAt);
        channelRepository.DidNotReceive().AddTarget(Arg.Any<ChannelTarget>());
    }

    [Fact]
    public async Task RejectsAlreadyUsedCode()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var binding = SetUpBinding(cancellationToken);
        var usedAt = UtcNow.AddMinutes(-2);
        binding.UsedAt = usedAt;

        var bound = await bindingService.TryBindAsync(Request, cancellationToken);

        Assert.False(bound);
        Assert.Equal(usedAt, binding.UsedAt);
        channelRepository.DidNotReceive().AddTarget(Arg.Any<ChannelTarget>());
    }

    [Fact]
    public async Task RejectsCodeIssuedForDifferentChannelType()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var binding = SetUpBinding(cancellationToken);
        var request = Request with { Type = (ChannelType)int.MaxValue };

        var bound = await bindingService.TryBindAsync(request, cancellationToken);

        Assert.False(bound);
        Assert.Null(binding.UsedAt);
        channelRepository.DidNotReceive().AddTarget(Arg.Any<ChannelTarget>());
    }

    [Fact]
    public async Task KeepsCodeAvailableWhenTargetIsAlreadyBound()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var binding = SetUpBinding(cancellationToken);
        channelRepository.TargetExistsAsync(Request.Type, Request.Address, cancellationToken)
            .Returns(true);

        var bound = await bindingService.TryBindAsync(Request, cancellationToken);

        Assert.False(bound);
        Assert.Null(binding.UsedAt);
        channelRepository.DidNotReceive().AddTarget(Arg.Any<ChannelTarget>());
    }

    private ChannelBinding SetUpBinding(CancellationToken cancellationToken)
    {
        var binding = new ChannelBinding
        {
            Id = Guid.NewGuid(),
            TeamId = Guid.NewGuid(),
            Type = Request.Type,
            CodeHash = SecretTokens.Hash(Request.Code),
            CreatedAt = UtcNow.AddMinutes(-10),
            ExpiresAt = UtcNow.AddMinutes(50)
        };

        channelRepository.FindBindingByCodeHashAsync(binding.CodeHash, cancellationToken)
            .Returns(binding);

        return binding;
    }
}
