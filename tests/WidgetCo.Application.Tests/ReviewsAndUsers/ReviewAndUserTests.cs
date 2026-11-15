using FluentValidation.TestHelper;
using NSubstitute;
using Shouldly;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Ports;
using WidgetCo.Application.Reviews.Commands.PostReview;
using WidgetCo.Application.Users.Commands.RegisterUser;
using WidgetCo.Application.Users.Queries.GetUser;
using WidgetCo.Domain.Reviews;
using WidgetCo.Domain.Users;
using static WidgetCo.Application.Tests.TestData;

namespace WidgetCo.Application.Tests.ReviewsAndUsers;

public class PostReviewTests
{
    private readonly IProductReadRepository _products = Substitute.For<IProductReadRepository>();
    private readonly IReviewWriteRepository _reviews = Substitute.For<IReviewWriteRepository>();

    private PostReviewHandler Handler() => new(_products, _reviews, new FixedTimeProvider(Now));

    [Fact]
    public async Task Review_for_an_existing_product_is_stored_anonymously()
    {
        var productId = Guid.NewGuid();
        _products.ExistsAsync(productId, Arg.Any<CancellationToken>()).Returns(true);

        var id = await Handler().Handle(new PostReviewCommand(productId, 5, "Top", "Great widget", null), CancellationToken.None);

        await _reviews.Received(1).AddAsync(
            Arg.Is<Review>(r => r.Id == id && r.ProductId == productId && r.Alias == Review.AnonymousAlias && r.CreatedUtc == Now),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Review_for_an_unknown_product_gives_not_found()
    {
        await Should.ThrowAsync<NotFoundException>(() =>
            Handler().Handle(new PostReviewCommand(Guid.NewGuid(), 5, null, "Great", null), CancellationToken.None));

        await _reviews.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public void Validator_reports_every_problem_at_once()
    {
        var result = new PostReviewValidator().TestValidate(
            new PostReviewCommand(Guid.NewGuid(), 7, null, "write me at me@example.com", null));

        result.ShouldHaveValidationErrorFor(c => c.Rating);
        result.ShouldHaveValidationErrorFor(c => c.Body);
    }
}

public class UserTests
{
    private readonly IUserDirectory _users = Substitute.For<IUserDirectory>();

    [Fact]
    public async Task Register_stores_the_user_with_a_random_id()
    {
        var id = await new RegisterUserHandler(_users, new FixedTimeProvider(Now))
            .Handle(new RegisterUserCommand("Jan Jansen", "jan@example.com", AddressDto()), CancellationToken.None);

        id.Version.ShouldBe(4); // random: Table Storage partitions by key RANGE, so no time-ordered keys
        await _users.Received(1).CreateAsync(Arg.Is<UserProfile>(u => u.Id == id && u.Email == "jan@example.com"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Register_with_invalid_email_is_rejected()
        => new RegisterUserValidator().TestValidate(new RegisterUserCommand("Jan", "nope", AddressDto()))
            .ShouldHaveValidationErrorFor(c => c.Email);

    [Fact]
    public async Task GetUser_maps_the_profile()
    {
        var user = NewUser();
        _users.GetAsync(user.Id, Arg.Any<CancellationToken>()).Returns(user);

        var dto = await new GetUserHandler(_users).Handle(new GetUserQuery(user.Id), CancellationToken.None);

        dto.Id.ShouldBe(user.Id);
        dto.Address.City.ShouldBe("Haarlem");
    }

    [Fact]
    public async Task GetUser_of_unknown_user_gives_not_found()
    {
        await Should.ThrowAsync<NotFoundException>(() =>
            new GetUserHandler(_users).Handle(new GetUserQuery(Guid.NewGuid()), CancellationToken.None));
    }
}
