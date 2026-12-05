using System.Reflection;
using JobHunting.Application.Dtos.Request;
using JobHunting.Application.Services.Service;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Repositories;
using Microsoft.AspNetCore.Identity;

namespace JobHunting.Tests;

public class UserRegistrationTests
{
    //[Fact]
    //public async Task NewEmailCreatesUser()
    //{
    //    var repository = DispatchProxy.Create<IUserRepository, UserRepositoryProxy>();
    //    var proxy = (UserRepositoryProxy)repository;
    //    //var service = new UserService(repository, new PasswordHasher<User>());

    //    var result = await service.CreateAsync(new CreateUserRequest("New", null, "User", "new@example.test", "password123"));

    //    Assert.True(result.IsSuccess);
    //    Assert.Equal("new@example.test", result.Value!.Email);
    //    Assert.Equal(1, proxy.AddCount);
    //}

    //[Fact]
    //public async Task ExistingEmailReturnsConflictWithoutCreatingUser()
    //{
    //    var repository = DispatchProxy.Create<IUserRepository, UserRepositoryProxy>();
    //    var proxy = (UserRepositoryProxy)repository;
    //    proxy.Existing = User.Create("Existing", null, "User", "used@example.test", "hash");
    //    var service = new UserService(repository, new PasswordHasher<User>());

    //    var result = await service.CreateAsync(new CreateUserRequest("New", null, "User", "used@example.test", "password123"));

    //    Assert.True(result.IsFailure);
    //    Assert.Equal("Email is already in use", result.Error!.Message);
    //    Assert.Equal(0, proxy.AddCount);
    //}

    public class UserRepositoryProxy : DispatchProxy
    {
        public User? Existing { get; set; }
        public int AddCount { get; private set; }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method?.Name == nameof(IUserRepository.GetByEmailAsync))
                return Task.FromResult(Existing);
            if (method?.Name == nameof(IUserRepository.AddAsync))
            {
                AddCount++;
                return Task.CompletedTask;
            }
            throw new NotSupportedException(method?.Name);
        }
    }
}
