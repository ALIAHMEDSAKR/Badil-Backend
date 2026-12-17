using Badil.Application.Common.Behaviors;
using Badil.Application.Common.Exceptions;
using Badil.Application.Features.Ping;

namespace Badil.Application.Tests.Features.Ping;

public sealed class ValidationBehaviorTests
{
    [Fact]
    public async Task Handle_WhenPingNameIsEmpty_ShouldThrowAndNotInvokeHandler()
    {
        // Arrange
        var behavior = new ValidationBehavior<PingQuery, PingResponse>(
            [new PingQueryValidator()]);
        var request = new PingQuery(string.Empty);
        var handlerWasCalled = false;

        // Act
        var exception = await Assert.ThrowsAsync<RequestValidationException>(
            () => behavior.Handle(
                request,
                () =>
                            {
                    handlerWasCalled = true;
                    return Task.FromResult(new PingResponse("Should not run", DateTime.UtcNow));
                },
                CancellationToken.None));

        // Assert
        Assert.False(handlerWasCalled);
        Assert.True(exception.Errors.ContainsKey(nameof(PingQuery.Name)));
        Assert.NotEmpty(exception.Errors[nameof(PingQuery.Name)]);
    }
}
