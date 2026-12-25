# BookHub

Online bookshop in ASP.NET Core (.NET 8): `BookHub.Mvc` is the web shop, `BookHub` the REST API. Both share
`BusinessLayer` and `DataAccessLayer`. See [docs/TECHNICAL_OVERVIEW.md](docs/TECHNICAL_OVERVIEW.md) for the design.

## Web shop

```sh
dotnet run --project BookHub.Mvc
```

It needs no secrets. On the first start it creates both SQLite databases with migrations: the shop with sample data
and `BookHubMvcIdentity.db` for logins, which starts without accounts.

To get an administrator, set an e-mail and a password before the start. The account is created when it does not exist:

```sh
dotnet user-secrets set "AdminAccount:Email" "<e-mail>" --project BookHub.Mvc
dotnet user-secrets set "AdminAccount:Password" "<password>" --project BookHub.Mvc
```

## API

The API does not start until these settings are present:

| Setting | Needed | Meaning |
|---|---|---|
| `Auth:Token` | always | Shared token that clients send as `Authorization: Bearer <token>` |
| `Jwt:Key` | always | Key that verifies the user token in the `X-JWT` header, at least 32 bytes |
| `Jwt:Issuer`, `Jwt:Audience` | outside Development | Expected issuer and audience of the user token |
| `ConnectionStrings:BookHubConnection` | outside Development | SQL Server connection string (Development uses SQLite) |

```sh
dotnet user-secrets set "Auth:Token" "<random value>" --project BookHub
dotnet user-secrets set "Jwt:Key" "<random value, 32 or more characters>" --project BookHub
dotnet run --project BookHub
```

User secrets work only in Development. Elsewhere use environment variables with the `BOOKHUB_` prefix and `__`
between levels, for example `BOOKHUB_Auth__Token`.

Reading the catalogue needs only the shared token. Everything else also needs a user token in `X-JWT`, signed with HS256.
The user is found by its `email` claim and can work only with their own carts, orders, wishlists, reviews and account.
The claim `role: Admin` gives access to everything, including changes of the catalogue, users, gift cards and coupons.

## Tests

```sh
dotnet test Tests
```

The tests need no secrets and use throwaway databases.
