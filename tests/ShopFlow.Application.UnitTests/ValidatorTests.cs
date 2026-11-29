using FluentValidation.TestHelper;
using ShopFlow.Application.Features;
using ShopFlow.Application.Features.Auth;
using ShopFlow.Application.Features.Orders;

namespace ShopFlow.Application.UnitTests;

/// <summary>
/// Concept: <b>testing FluentValidation rules</b> with the <c>TestValidate</c> helper (Handbook §12.5, §17.2).
/// Validators are pure: they take an object and return errors, so no mocks are needed.
/// </summary>
public class RegisterUserCommandValidatorTests
{
    private readonly RegisterUserCommandValidator _validator = new();

    private static RegisterUserCommand ValidCommand() =>
        new("new.user@shopflow.local", "New User", "Str0ng!Pass", "South");

    [Fact]
    public void Validate_ValidCommand_HasNoErrors()
    {
        var result = _validator.TestValidate(ValidCommand());

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public void Validate_BadEmail_HasErrorOnEmail(string email)
    {
        var result = _validator.TestValidate(ValidCommand() with { Email = email });

        result.ShouldHaveValidationErrorFor(x => x.Email);
    }

    // Each row breaks exactly ONE password rule.
    [Theory]
    [InlineData("Sh0rt!")]            // fewer than 8 characters
    [InlineData("alllowercase1!")]    // no upper-case letter
    [InlineData("ALLUPPERCASE1!")]    // no lower-case letter
    [InlineData("NoDigitsHere!")]     // no digit
    [InlineData("NoSpecial123")]      // no special character
    public void Validate_WeakPassword_HasErrorOnPassword(string password)
    {
        var result = _validator.TestValidate(ValidCommand() with { Password = password });

        result.ShouldHaveValidationErrorFor(x => x.Password);
        result.ShouldNotHaveValidationErrorFor(x => x.Email);   // other properties are unaffected
    }

    [Fact]
    public void Validate_UnknownRegion_HasErrorOnRegion()
    {
        var result = _validator.TestValidate(ValidCommand() with { Region = "Mars" });

        result.ShouldHaveValidationErrorFor(x => x.Region);
    }
}

/// <summary>Validation of a nested list (<c>RuleForEach</c>) and a nested object: errors are keyed like <c>Items[0].Quantity</c>.</summary>
public class PlaceOrderCommandValidatorTests
{
    private readonly PlaceOrderCommandValidator _validator = new();

    private static PlaceOrderCommand ValidCommand() =>
        new([new PlaceOrderItem(Guid.NewGuid(), 2)], new AddressDto("12 MG Road", "Bengaluru", "KA", "560001", "IN"), null);

    [Fact]
    public void Validate_ValidCommand_HasNoErrors()
    {
        _validator.TestValidate(ValidCommand()).ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_NoItems_HasErrorOnItems()
    {
        var command = ValidCommand() with { Items = [] };

        _validator.TestValidate(command).ShouldHaveValidationErrorFor(x => x.Items);
    }

    [Fact]
    public void Validate_QuantityZero_HasErrorOnThatItemsQuantity()
    {
        var command = ValidCommand() with { Items = [new PlaceOrderItem(Guid.NewGuid(), 0)] };

        // The string overload is used because the property path contains an index.
        _validator.TestValidate(command).ShouldHaveValidationErrorFor("Items[0].Quantity");
    }

    [Fact]
    public void Validate_SameProductTwice_HasErrorOnItems()
    {
        var productId = Guid.NewGuid();
        var command = ValidCommand() with { Items = [new PlaceOrderItem(productId, 1), new PlaceOrderItem(productId, 2)] };

        _validator.TestValidate(command).ShouldHaveValidationErrorFor(x => x.Items);
    }

    [Fact]
    public void Validate_CountryNotTwoLetters_HasErrorOnCountry()
    {
        var command = ValidCommand() with { ShippingAddress = new AddressDto("12 MG Road", "Bengaluru", "KA", "560001", "IND") };

        _validator.TestValidate(command).ShouldHaveValidationErrorFor("ShippingAddress.Country");
    }

    [Fact]
    public void Validate_DiscountCodeTooLong_HasErrorOnDiscountCode()
    {
        var command = ValidCommand() with { DiscountCode = new string('X', 31) };

        _validator.TestValidate(command).ShouldHaveValidationErrorFor(x => x.DiscountCode);
    }
}
