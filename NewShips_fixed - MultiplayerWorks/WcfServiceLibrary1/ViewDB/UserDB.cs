using System;
using System.Collections.Generic;
using System.Data.OleDb;
using Model;

namespace ViewDB
{
    public class UserDB : BaseDB
    {
        protected override Base NewEntity()
        {
            return new User();
        }
        protected override Base CreateModel(Base entity)
        {
            base.CreateModel(entity);
            if(entity != null)
            {
                try
                {
                    User user = (User)entity;
                    user.Username = reader["Username"].ToString();
                    user.PasswordHash = reader["PasswordHash"].ToString();
                    user.Gmail = reader["Gmail"].ToString();
                }
                catch
                {
                    Console.WriteLine("No ID in DB");
                }
                return entity;
            }
            return null;
        }
        public override int AddToDB(Base entity)
        {
            User user = (User)entity;
            int records = 0;
            try
            {
                var cmd = new OleDbCommand(
                    "INSERT INTO UserDataTable (Username, PasswordHash, Gmail) VALUES (?, ?, ?)");
                cmd.Parameters.AddWithValue("?", user.Username);
                cmd.Parameters.AddWithValue("?", user.PasswordHash);
                cmd.Parameters.AddWithValue("?", user.Gmail);
                cmd.Connection = connection;
                connection.Open();
                records = cmd.ExecuteNonQuery();
            }
            catch (Exception e)
            {
                System.Diagnostics.Debug.WriteLine(e.Message);
                throw new Exception(e.Message);
            }
            finally
            {
                if (connection.State == System.Data.ConnectionState.Open)
                    connection.Close();
            }
            return records;
        }

        public User GetByUsername(string username)
        {
            // 1. הגדרת השאילתה עם סימן שאלה במקום הערך
            string sqlstr = "SELECT * FROM UserDataTable WHERE [Username] = ?";

            // 2. ניקוי פרמטרים קודמים והוספת הפרמטר החדש בצורה בטוחה
            command.Parameters.Clear();
            command.Parameters.AddWithValue("?", username);

            // 3. הרצת השאילתה דרך הפעולה Select הקיימת ב-BaseDB
            List<Base> u = Select(sqlstr);

            if (u != null && u.Count == 1)
            {
                return (User)u[0];
            }
            return null;

        }

        public User GetById(int Id)
        {
            string sqlstr = $"select * from UserDataTable where [Id]='{Id}'";
            List<Base> u = Select(sqlstr);
            UserList users = new UserList(u);
            if (u.Count == 1)
            {
                return users[0];
            }
            return null;
        }
    }
}