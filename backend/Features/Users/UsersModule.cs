using ShopManagement.Api.Features.Users.Services;

namespace ShopManagement.Api.Features.Users;

public static class UsersModule
{
    public static IServiceCollection AddUsersFeature(this IServiceCollection services)
    {
        services.AddScoped<UserService>();
        return services;
    }
}
