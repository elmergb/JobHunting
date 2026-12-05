using System;
using System.Collections.Generic;
using System.Text;

namespace JobHunting.Application.Services.Interface
{
    public interface ICurrentUserService
    {
        string? UserId { get; }
        Guid? SessionId => null;
        bool IsAuthenticated { get; }
    }
}
