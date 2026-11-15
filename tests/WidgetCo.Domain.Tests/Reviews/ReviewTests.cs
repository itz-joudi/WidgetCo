using Shouldly;
using WidgetCo.Domain.Common;
using WidgetCo.Domain.Reviews;

namespace WidgetCo.Domain.Tests.Reviews;

public class ReviewTests
{
    private static Review Create(int rating = 4, string? title = "Great", string body = "Works as advertised.", string? alias = null)
        => Review.Create(Guid.NewGuid(), Guid.NewGuid(), rating, title, body, alias, TestData.Now);

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void Rating_outside_1_to_5_is_rejected(int rating)
    {
        Should.Throw<DomainException>(() => Create(rating: rating));
    }

    [Fact]
    public void Body_longer_than_2000_characters_is_rejected()
    {
        Should.Throw<DomainException>(() => Create(body: new string('a', Review.MaxBodyLength + 1)));
    }

    [Fact]
    public void Empty_body_is_rejected()
    {
        Should.Throw<DomainException>(() => Create(body: "   "));
    }

    [Theory]
    [InlineData("Mail me at jan.jansen@example.com for details")]
    [InlineData("JAN@EXAMPLE.NL")]
    public void Body_with_an_email_address_is_rejected_to_protect_anonymity(string body)
    {
        Should.Throw<DomainException>(() => Create(body: body)).Message.ShouldContain("e-mail");
    }

    [Fact]
    public void Alias_with_an_email_address_is_rejected()
    {
        Should.Throw<DomainException>(() => Create(alias: "piet@example.com"));
    }

    [Fact]
    public void Missing_alias_becomes_Anonymous()
    {
        Create(alias: "  ").Alias.ShouldBe(Review.AnonymousAlias);
    }

    [Fact]
    public void Valid_review_keeps_its_values_and_has_no_personal_data()
    {
        var review = Create(rating: 5, title: "Top", body: "Best widget ever", alias: "WidgetFan");

        review.Rating.ShouldBe(5);
        review.Alias.ShouldBe("WidgetFan");
        // Anonymity by design: the type simply has no user / e-mail / IP property.
        typeof(Review).GetProperties().Select(p => p.Name)
            .ShouldNotContain(n => n.Contains("User") || n.Contains("Email") || n.Contains("Ip"));
    }
}
