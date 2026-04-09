using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Model;
using ViewDB;
using BusinessLogic.Security;

namespace BusinessLogic.Users
{
    public class UserManager
    {
        private static readonly UserManager _instance = new UserManager();
        private UserManager() { }
        public static UserManager Instance => _instance;

        private readonly UserDB _userDb = new UserDB();
        private readonly ConcurrentDictionary<string, UserSession> _sessions = new ConcurrentDictionary<string, UserSession>();
        private class UserSession
        {
            public User User { get; set; }
            public DateTime Expiry { get; set; }
        }

        public RegisterResult Register(string username, string password, string email)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(email))
                return new RegisterResult { Success = false, Message = "All fields are required." };

            if (password.Length < 6)
                return new RegisterResult { Success = false, Message = "Password must be at least 6 characters." };

            try
            {
                var existing = _userDb.GetByUsername(username);
                if (existing != null)
                    return new RegisterResult { Success = false, Message = "Username already exists." };

                string hash = PasswordManager.Hash(password);

                var user = new User
                {
                    Username = username,
                    PasswordHash = hash,
                    Gmail = email
                };

                if (_userDb.AddToDB(user) != 1)
                    return new RegisterResult { Success = false, Message = "Database insertion failed." };

                return new RegisterResult { Success = true, Message = "User registered successfully." };
            }
            catch (Exception ex)
            {
                return new RegisterResult { Success = false, Message = "An unexpected error occurred." };
            }
        }

        public LoginResult Login(string username, string password)
        {
            var user = _userDb.GetByUsername(username);
            if (user == null || !PasswordManager.Verify(password, user.PasswordHash))
                return new LoginResult { Success = false, Message = "Invalid credentials" };

            return new LoginResult
            {
                Success = true,
                Message = "Success",
                UserId = user.Id,
                Username = user.Username
            };
        }

        public User GetUserByToken(string token)
        {
            if (string.IsNullOrEmpty(token)) return null;

            if (_sessions.TryGetValue(token, out var session))
            {
                if (DateTime.UtcNow < session.Expiry)
                {
                    session.Expiry = DateTime.UtcNow.AddHours(2);
                    return session.User;
                }
                _sessions.TryRemove(token, out _);
            }
            return null;
        }

        public void Logout(string token)
        {
            if (!string.IsNullOrEmpty(token))
            {
                _sessions.TryRemove(token, out _);
            }
        }
    }
}