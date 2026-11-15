using Shouldly;
using WidgetCo.Domain.Common;
using WidgetCo.Domain.Users;

namespace WidgetCo.Domain.Tests.Common;

public class AddressAndUserTests
{
    [Theory]
    [InlineData("NLD")]
    [InlineData("1A")]
    [InlineData("")]
    public void Country_must_be_a_two_letter_code(string country)
    {
        Should.Throw<DomainException>(() => new Address("Street 1", "Haarlem", "2011AB", country));
    }

    [Fact]
    public void Country_is_normalised_to_upper_case()
    {
        new Address("Street 1", "Haarlem", "2011AB", "nl").Country.ShouldBe("NL");
    }

    [Fact]
    public void Addresses_with_the_same_values_are_equal()
    {
        new Address("Street 1", "Haarlem", "2011AB", "NL").ShouldBe(new Address("Street 1", "Haarlem", "2011AB", "NL"));
    }

    [Fact]
    public void User_email_is_normalised_to_lower_case()
    {
        var user = UserProfile.Create(Guid.NewGuid(), "Jan", "Jan@Example.COM", TestData.Address(), TestData.Now);

        user.Email.ShouldBe("jan@example.com");
    }

    [Fact]
    public void User_without_valid_email_is_rejected()
    {
        Should.Throw<DomainException>(() => UserProfile.Create(Guid.NewGuid(), "Jan", "not-an-email", TestData.Address(), TestData.Now));
    }
}
