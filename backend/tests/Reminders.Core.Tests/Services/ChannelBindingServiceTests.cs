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
        ChannelType.Telegram, "-123456789", "Тестовый чат", "binding-code", "https://t.me/example"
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
        Assert.Null(binding.FailureReason);
        Assert.Equal(UtcNow, binding.UsedAt);
        var target = Assert.Single(stagedTargets);
        Assert.NotEqual(Guid.Empty, target.Id);
        Assert.Equal(binding.TeamId, target.TeamId);
        Assert.Equal(Request.Type, target.Type);
        Assert.Equal(Request.Address, target.Address);
        Assert.Equal(Request.Title, target.Title);
        Assert.Equal(Request.ChatLink, target.ChatLink);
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
        Assert.Null(binding.FailureReason);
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
        Assert.Null(binding.FailureReason);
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
    public async Task FailsBindingWhenTargetIsAlreadyBound()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var binding = SetUpBinding(cancellationToken);
        channelRepository.TargetExistsAsync(Request.Type, Request.Address, cancellationToken)
            .Returns(true);

        var bound = await bindingService.TryBindAsync(Request, cancellationToken);

        Assert.False(bound);
        Assert.Null(binding.UsedAt);
        Assert.Contains("другой команде", binding.FailureReason);
        channelRepository.DidNotReceive().AddTarget(Arg.Any<ChannelTarget>());
    }

    [Fact]
    public async Task RejectsSecondConnectionOfTheSameType()
    {
        var token = TestContext.Current.CancellationToken;
        var binding = SetUpBinding(token);
        channelRepository.ListTargetsAsync(binding.TeamId, token)
            .Returns(new[] { new ChannelTarget { Type = Request.Type, Address = "-100" } });

        Assert.False(await bindingService.TryBindAsync(Request, token));

        Assert.Null(binding.UsedAt);
        Assert.Contains("замену чата", binding.FailureReason);
        channelRepository.DidNotReceive().AddTarget(Arg.Any<ChannelTarget>());
    }

    [Theory]
    [InlineData("-100", "Этот чат уже подключён.")]
    [InlineData("-200", "другой команде")]
    public async Task KeepsCurrentChatWhenReplacementIsTheSameOrAlreadyTaken(string address, string reason)
    {
        var token = TestContext.Current.CancellationToken;
        var binding = SetUpBinding(token);
        var current = SetUpCurrentTarget(binding, ChannelBindingKind.Replace, token);
        channelRepository.TargetExistsAsync(Request.Type, address, token).Returns(true);

        Assert.False(await bindingService.TryBindAsync(Request with { Address = address }, token));

        Assert.Contains(reason, binding.FailureReason);
        Assert.Null(binding.UsedAt);
        await channelRepository.DidNotReceive().DetachTargetAsync(
            binding.TeamId, current.Id, Arg.Any<DateTime>(), token);
        channelRepository.DidNotReceive().AddTarget(Arg.Any<ChannelTarget>());
    }

    [Fact]
    public async Task DoesNotCreateReplacementWhenDetachFails()
    {
        var token = TestContext.Current.CancellationToken;
        var binding = SetUpBinding(token);
        var current = SetUpCurrentTarget(binding, ChannelBindingKind.Replace, token);
        channelRepository.DetachTargetAsync(binding.TeamId, current.Id, UtcNow, token).Returns(false);

        Assert.False(await bindingService.TryBindAsync(Request, token));

        Assert.Null(binding.UsedAt);
        Assert.Contains("больше не подключён", binding.FailureReason);
        await channelRepository.Received(1).DetachTargetAsync(binding.TeamId, current.Id, UtcNow, token);
        channelRepository.DidNotReceive().AddTarget(Arg.Any<ChannelTarget>());
    }

    [Fact]
    public async Task RejectsReconnectionFromAnotherChat()
    {
        var token = TestContext.Current.CancellationToken;
        var binding = SetUpBinding(token);
        var current = SetUpCurrentTarget(binding, ChannelBindingKind.Reconnect, token);

        Assert.False(await bindingService.TryBindAsync(Request, token));

        Assert.Null(binding.UsedAt);
        Assert.Contains("исходный чат", binding.FailureReason);
        Assert.Equal("Бот удалён", current.BrokenReason);
        Assert.Equal("Старое название", current.Title);
        channelRepository.DidNotReceive().AddTarget(Arg.Any<ChannelTarget>());
    }

    [Theory]
    [InlineData(ChannelBindingKind.Replace)]
    [InlineData(ChannelBindingKind.Reconnect)]
    public async Task FailsWhenOriginalChatIsNoLongerActive(ChannelBindingKind kind)
    {
        var token = TestContext.Current.CancellationToken;
        var binding = SetUpBinding(token);
        binding.Kind = kind;
        binding.TargetId = Guid.NewGuid();

        Assert.False(await bindingService.TryBindAsync(Request, token));

        Assert.Contains("больше не подключён", binding.FailureReason);
        Assert.Null(binding.UsedAt);
        channelRepository.DidNotReceive().AddTarget(Arg.Any<ChannelTarget>());
    }

    [Fact]
    public async Task DatabaseErrorDoesNotFinishBinding()
    {
        var token = TestContext.Current.CancellationToken;
        var binding = SetUpBinding(token);
        channelRepository.TargetExistsAsync(Request.Type, Request.Address, token)
            .Returns(Task.FromException<bool>(new TimeoutException()));

        await Assert.ThrowsAsync<TimeoutException>(() => bindingService.TryBindAsync(Request, token));

        Assert.Null(binding.FailureReason);
        Assert.Null(binding.UsedAt);
    }

    private ChannelTarget SetUpCurrentTarget(
        ChannelBinding binding, ChannelBindingKind kind, CancellationToken token)
    {
        var current = new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = binding.TeamId,
            Type = Request.Type,
            Address = "-100",
            Title = "Старое название",
            BrokenReason = "Бот удалён"
        };

        binding.Kind = kind;
        binding.TargetId = current.Id;
        channelRepository.FindTargetAsync(binding.TeamId, current.Id, token).Returns(current);
        return current;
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

        channelRepository.ListTargetsAsync(binding.TeamId, cancellationToken)
            .Returns(Array.Empty<ChannelTarget>());
        channelRepository.FindBindingForUpdateAsync(binding.CodeHash, cancellationToken)
            .Returns(binding);

        return binding;
    }
}
