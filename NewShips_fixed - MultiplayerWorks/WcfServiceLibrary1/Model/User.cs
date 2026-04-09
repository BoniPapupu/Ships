using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Runtime.Serialization;

namespace Model
{
    public class User: Base
    {
        public string Username { get; set; }
        public string PasswordHash { get; set; }
        public string Gmail { get; set; }

    }
}
