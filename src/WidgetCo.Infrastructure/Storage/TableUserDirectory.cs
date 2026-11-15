using Azure;
using Azure.Data.Tables;
using WidgetCo.Application.Common.Exceptions;
using WidgetCo.Application.Ports;
using WidgetCo.Domain.Common;
using WidgetCo.Domain.Users;

namespace WidgetCo.Infrastructure.Storage;

/// <summary>
/// User directory in Azure Table Storage, in its OWN table: the other department can be given a
/// table-scoped, read-only SAS for exactly this table, without any access to orders, catalog or reviews.
/// Key design: PartitionKey = userId, RowKey = "profile". Every lookup is a POINT QUERY (PartitionKey +
/// RowKey), the fastest and cheapest Table operation, and random user ids spread users over all partitions.
/// </summary>
internal sealed class TableUserDirectory(TableServiceClient service) : IUserDirectory
{
    private TableClient Table => service.GetTableClient(StorageNames.UsersTable);

    public async Task<UserProfile?> GetAsync(Guid userId, CancellationToken cancellationToken)
    {
        var response = await Table.GetEntityIfExistsAsync<UserEntity>(userId.ToString(), UserEntity.ProfileRowKey, cancellationToken: cancellationToken);
        return response.HasValue ? response.Value!.ToDomain() : null;
    }

    public async Task CreateAsync(UserProfile user, CancellationToken cancellationToken)
    {
        try
        {
            await Table.AddEntityAsync(UserEntity.FromDomain(user), cancellationToken);
        }
        catch (RequestFailedException ex) when (ex.Status == 409)
        {
            throw new ConflictException($"User '{user.Id}' already exists.");
        }
    }
}

internal sealed class UserEntity : ITableEntity
{
    /// <summary>Fixed RowKey leaves room for more rows per user later (e.g. "preferences") in the same partition.</summary>
    public const string ProfileRowKey = "profile";

    public string PartitionKey { get; set; } = "";
    public string RowKey { get; set; } = ProfileRowKey;
    public DateTimeOffset? Timestamp { get; set; }
    public ETag ETag { get; set; }

    public string DisplayName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Street { get; set; } = "";
    public string City { get; set; } = "";
    public string PostalCode { get; set; } = "";
    public string Country { get; set; } = "";
    public DateTimeOffset CreatedUtc { get; set; }

    public static UserEntity FromDomain(UserProfile u) => new()
    {
        PartitionKey = u.Id.ToString(),
        DisplayName = u.DisplayName,
        Email = u.Email,
        Street = u.Address.Street,
        City = u.Address.City,
        PostalCode = u.Address.PostalCode,
        Country = u.Address.Country,
        CreatedUtc = u.CreatedUtc,
    };

    public UserProfile ToDomain()
        => UserProfile.Create(Guid.Parse(PartitionKey), DisplayName, Email, new Address(Street, City, PostalCode, Country), CreatedUtc);
}
