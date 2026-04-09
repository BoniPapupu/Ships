using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BCrypt.Net;

namespace ClassLibrary1
{
    public static class Class1
    {
        public static string Hash(string password)
        {
            string hash = BCrypt.Net.BCrypt.HashPassword("1234");
            bool ok = BCrypt.Net.BCrypt.Verify("1234", hash);
            return BCrypt.Net.BCrypt.HashPassword(password);

        }

    }
}
