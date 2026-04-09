using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;

namespace Model
{
    [CollectionDataContract]
    public class UserList: List<User>
    {
        public UserList() { }
        public UserList(IEnumerable<Base> List) : base(List.Cast<User>().ToList()) { }
    }
}
