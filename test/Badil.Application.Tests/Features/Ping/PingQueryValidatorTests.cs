using Badil.Application.Features.Ping; 
using FluentValidation.TestHelper;

namespace Badil.Application.Tests.Features.Ping;

public class PingQueryValidatorTests
{
    private readonly PingQueryValidator _validator = new();

    [Fact]
    public void Validate_WhenNameIsEmpty_ShouldHaveValidationError()
    {
        // Arrange
        var query = new PingQuery(string.Empty);

        // Act
        var result = _validator.TestValidate(query);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public void Validate_WhenNameIsNull_ShouldHaveValidationError()
    {
        var query = new PingQuery(null);

        var result = _validator.TestValidate(query);

        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public void Validate_WhenNameExceeds20Characters_ShouldHaveValidationError()
    {
        // Arrange
        var twentyOneChars = new string('a', 21);
        var query = new PingQuery(twentyOneChars);

        // Act
        var result = _validator.TestValidate(query);

        // Assert
        result.ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public void Validate_WhenNameIsValid_ShouldNotHaveValidationError()
    {
        // Arrange
        var query = new PingQuery("ajli");

        // Act
        var result = _validator.TestValidate(query);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}