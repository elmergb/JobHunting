using System;
using System.Collections.Generic;
using System.Text;

namespace JobHunting.Application.Dtos.Request
{
    public class ChangeProfile
    {
        public record ChangePassword(string currentPassword, string newPassword, string confirmPassword);

        public record ChangeEmail(string currentEmail, string newEmail);
        
    }
}
