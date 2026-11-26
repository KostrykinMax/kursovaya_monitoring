using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Kursovaya_Kostrykin
{
    internal class AuthResult
    {
        public bool Success { get; set; }
        public string Role { get; set; }
        public string Message { get; set; }
        public string ApartmentNumber { get; set; }
    }

    internal class LocalUser
    {
        public string Login { get; set; }
        public string PasswordHash { get; set; }
        public string Role { get; set; }
        public bool IsActive { get; set; }
        public string ApartmentNumber { get; set; }
    }

    internal class UserAccount
    {
        public string Login { get; set; }
        public string Role { get; set; }
        public bool IsActive { get; set; }
        public string Source { get; set; }
        public string PasswordHash { get; set; }
        public string ApartmentNumber { get; set; }
    }

    /// <summary>
    /// Проверка логина и пароля, регистрация и управление учётными записями.
    /// Основной источник — таблица dbo.Users_KURS. При недоступности базы данных
    /// используются встроенные учебные записи и локальный список пользователей.
    /// Каждая учётная запись пользователя связана с квартирой через ApartmentId.
    /// </summary>
    internal static class AuthService
    {
        internal const string AdminRole = "Администратор";
        internal const string OperatorRole = "Оператор";
        internal const string UserRole = "Пользователь";

        internal static readonly string[] RoleNames = { AdminRole, OperatorRole, UserRole };

        private static string LocalStorePath
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "Kursovaya_Kostrykin", "users.dat");
            }
        }

        /// <summary>
        /// Создаёт недостающие таблицы и поля. Вызывается один раз при запуске приложения.
        /// </summary>
        public static void EnsureStorage()
        {
            try
            {
                DataService.Execute(@"IF OBJECT_ID('dbo.Users_KURS', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Users_KURS
    (
        Id INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Users_KURS PRIMARY KEY,
        Login NVARCHAR(14) NOT NULL CONSTRAINT UQ_Users_KURS_Login UNIQUE,
        PasswordHash NVARCHAR(64) NOT NULL,
        Role NVARCHAR(20) NOT NULL,
        IsActive BIT NOT NULL CONSTRAINT DF_Users_KURS_IsActive DEFAULT 1,
        ApartmentId INT NULL CONSTRAINT FK_Users_KURS_Apartments
            FOREIGN KEY REFERENCES dbo.Apartments_KURS(Id)
    );
END");

                bool tenantColumnAdded = !DataService.ColumnExists("Apartments_KURS", "Tenants");
                if (tenantColumnAdded)
                {
                    DataService.Execute(@"ALTER TABLE dbo.Apartments_KURS ADD Tenants NVARCHAR(500) NULL;");
                    DataService.Execute(@"UPDATE dbo.Apartments_KURS
                        SET Tenants = Owner
                        WHERE Tenants IS NULL OR LTRIM(RTRIM(Tenants)) = '';");
                }

                object firstApartment = DataService.Scalar(
                    "SELECT TOP 1 Id FROM dbo.Apartments_KURS ORDER BY Number");

                SeedBuiltInUser("admin", AdminRole, null);
                SeedBuiltInUser("operator", OperatorRole, null);
                SeedBuiltInUser("user", UserRole, firstApartment);

                // Учётные записи, уже перенесённые в базу, не должны дублироваться локально.
                PruneLocalUsers();
            }
            catch
            {
                // База данных может быть недоступна — приложение продолжит работу
                // с локальным списком пользователей и встроенными записями.
            }
        }

        private static void SeedBuiltInUser(string login, string role, object apartmentId)
        {
            string hash = BuiltInHash(login);
            if (hash == null)
                return;

            DataService.Execute(@"IF NOT EXISTS (SELECT 1 FROM dbo.Users_KURS WHERE Login = @login)
    INSERT INTO dbo.Users_KURS (Login, PasswordHash, Role, IsActive, ApartmentId)
    VALUES (@login, @hash, @role, 1, @apartment)",
                DataService.P("@login", login),
                DataService.P("@hash", hash),
                DataService.P("@role", role),
                DataService.P("@apartment", apartmentId));

            if (role == UserRole && apartmentId != null && apartmentId != DBNull.Value)
                DataService.Execute(@"UPDATE dbo.Users_KURS SET ApartmentId = @apartment
                    WHERE Login = @login AND ApartmentId IS NULL",
                    DataService.P("@apartment", apartmentId),
                    DataService.P("@login", login));
        }

        internal static DataTable GetApartments()
        {
            try
            {
                return DataService.Query(@"SELECT Id, Number, Area, Residents, Owner, Tenants
                    FROM dbo.Apartments_KURS ORDER BY Number");
            }
            catch
            {
                // Для старой базы без поля Tenants используем собственника как жильца.
            }

            DataTable table = DataService.Query(
                "SELECT Id, Number, Area, Residents, Owner FROM dbo.Apartments_KURS ORDER BY Number");
            table.Columns.Add("Tenants", typeof(string));
            foreach (DataRow row in table.Rows)
                row["Tenants"] = row["Owner"];
            return table;
        }

        internal static DataRow GetApartmentInfo(string apartmentNumber)
        {
            if (string.IsNullOrWhiteSpace(apartmentNumber))
                return null;

            try
            {
                DataTable table = DataService.Query(@"SELECT Number, Area, Residents, Owner, Tenants
                    FROM dbo.Apartments_KURS WHERE Number = @number",
                    DataService.P("@number", apartmentNumber.Trim()));
                if (table.Rows.Count > 0)
                    return table.Rows[0];
            }
            catch
            {
                // Пробуем прочитать данные без дополнительного поля.
            }

            try
            {
                DataTable table = DataService.Query(@"SELECT Number, Area, Residents, Owner
                    FROM dbo.Apartments_KURS WHERE Number = @number",
                    DataService.P("@number", apartmentNumber.Trim()));
                if (table.Rows.Count == 0)
                    return null;
                table.Columns.Add("Tenants", typeof(string));
                table.Rows[0]["Tenants"] = table.Rows[0]["Owner"];
                return table.Rows[0];
            }
            catch
            {
                return null;
            }
        }

        private static object FindApartmentId(string apartmentNumber)
        {
            if (string.IsNullOrWhiteSpace(apartmentNumber))
                return null;
            return DataService.Scalar("SELECT Id FROM dbo.Apartments_KURS WHERE Number = @number",
                DataService.P("@number", apartmentNumber.Trim()));
        }

        /// <summary>
        /// Проверяет занятость логина непосредственно в базе данных.
        /// Возвращает null, если база недоступна и нужно использовать локальный список.
        /// </summary>
        private static bool? DatabaseLoginExists(string login)
        {
            try
            {
                object count = DataService.Scalar(
                    "SELECT COUNT(*) FROM dbo.Users_KURS WHERE Login = @login",
                    DataService.P("@login", login));
                return Convert.ToInt32(count) > 0;
            }
            catch
            {
                return null;
            }
        }

        private static void PruneLocalUsers()
        {
            foreach (LocalUser user in ReadLocalUsers())
                if (DatabaseLoginExists(user.Login) == true)
                    RemoveLocalUser(user.Login);
        }

        public static AuthResult Authenticate(string login, string password)
        {
            login = (login ?? string.Empty).Trim();
            password = password ?? string.Empty;

            string formatError = CheckCredentialsFormat(login, password);
            if (formatError != null)
                return new AuthResult { Message = formatError };

            string hash = Hash(password);

            try
            {
                var users = DataService.Query(@"SELECT u.Role, u.PasswordHash,
                        ISNULL(a.Number, '') AS ApartmentNumber
                    FROM dbo.Users_KURS u
                    LEFT JOIN dbo.Apartments_KURS a ON a.Id = u.ApartmentId
                    WHERE u.Login = @login AND u.IsActive = 1",
                    DataService.P("@login", login));

                if (users.Rows.Count > 0)
                {
                    string storedHash = users.Rows[0]["PasswordHash"].ToString();
                    if (!string.Equals(storedHash, hash, StringComparison.OrdinalIgnoreCase))
                        return new AuthResult { Message = "Неверный логин или пароль." };

                    string dbRole = users.Rows[0]["Role"].ToString();
                    if (IsKnownRole(dbRole))
                        return new AuthResult
                        {
                            Success = true,
                            Role = dbRole,
                            ApartmentNumber = users.Rows[0]["ApartmentNumber"].ToString()
                        };

                    return new AuthResult { Message = "Для учётной записи не определена роль." };
                }
            }
            catch
            {
                // База данных может быть недоступна — проверяем локальные записи.
            }

            foreach (LocalUser user in ReadLocalUsers())
            {
                if (user.Login != login)
                    continue;
                if (!user.IsActive)
                    return new AuthResult { Message = "Учётная запись отключена." };
                if (string.Equals(user.PasswordHash, hash, StringComparison.OrdinalIgnoreCase) && IsKnownRole(user.Role))
                    return new AuthResult
                    {
                        Success = true,
                        Role = user.Role,
                        ApartmentNumber = user.ApartmentNumber
                    };
                return new AuthResult { Message = "Неверный логин или пароль." };
            }

            string builtInHash = BuiltInHash(login);
            if (builtInHash != null && hash == builtInHash)
                return new AuthResult
                {
                    Success = true,
                    Role = BuiltInRole(login),
                    ApartmentNumber = login == "user" ? "101" : string.Empty
                };

            return new AuthResult { Message = "Неверный логин или пароль." };
        }

        /// <summary>
        /// Самостоятельная регистрация: только роль «Пользователь» и выбор квартиры.
        /// </summary>
        public static AuthResult Register(string login, string password, string confirm, string apartmentNumber)
        {
            login = (login ?? string.Empty).Trim();
            password = password ?? string.Empty;
            confirm = confirm ?? string.Empty;
            apartmentNumber = (apartmentNumber ?? string.Empty).Trim();

            string formatError = CheckCredentialsFormat(login, password);
            if (formatError != null)
                return new AuthResult { Message = formatError };

            if (!IsValidLogin(login))
                return new AuthResult { Message = "Логин может содержать только латинские буквы, цифры, «_» и «-»." };

            if (password != confirm)
                return new AuthResult { Message = "Пароли не совпадают." };

            if (string.IsNullOrEmpty(apartmentNumber))
                return new AuthResult { Message = "Выберите квартиру, в которой вы живёте." };

            if (FindApartmentId(apartmentNumber) == null)
                return new AuthResult { Message = "Выбранная квартира не найдена. Обновите список и попробуйте снова." };

            return CreateUser(login, password, UserRole, true, apartmentNumber);
        }

        /// <summary>
        /// Полный список учётных записей для администратора.
        /// </summary>
        public static List<UserAccount> GetUsers()
        {
            var result = new List<UserAccount>();

            try
            {
                DataTable table = DataService.Query(@"SELECT u.Login, u.Role, u.IsActive, u.PasswordHash,
                        ISNULL(a.Number, '') AS ApartmentNumber
                    FROM dbo.Users_KURS u
                    LEFT JOIN dbo.Apartments_KURS a ON a.Id = u.ApartmentId
                    ORDER BY u.Login");
                foreach (DataRow row in table.Rows)
                {
                    result.Add(new UserAccount
                    {
                        Login = row["Login"].ToString(),
                        Role = row["Role"].ToString(),
                        IsActive = Convert.ToBoolean(row["IsActive"]),
                        PasswordHash = row["PasswordHash"].ToString(),
                        ApartmentNumber = row["ApartmentNumber"].ToString(),
                        Source = "База данных"
                    });
                }
            }
            catch
            {
                // Используем локальный список и встроенные записи.
            }

            foreach (LocalUser local in ReadLocalUsers())
            {
                if (FindAccount(result, local.Login) != null)
                    continue;
                result.Add(new UserAccount
                {
                    Login = local.Login,
                    Role = local.Role,
                    IsActive = local.IsActive,
                    PasswordHash = local.PasswordHash,
                    ApartmentNumber = local.ApartmentNumber,
                    Source = "Локально"
                });
            }

            foreach (string login in new[] { "admin", "operator", "user" })
            {
                if (FindAccount(result, login) != null)
                    continue;
                result.Add(new UserAccount
                {
                    Login = login,
                    Role = BuiltInRole(login),
                    IsActive = true,
                    PasswordHash = BuiltInHash(login),
                    ApartmentNumber = login == "user" ? "101" : string.Empty,
                    Source = "Встроенная"
                });
            }

            result.Sort((a, b) => string.Compare(a.Login, b.Login, StringComparison.OrdinalIgnoreCase));
            return result;
        }

        public static AuthResult CreateUser(string login, string password, string role, bool isActive, string apartmentNumber)
        {
            login = (login ?? string.Empty).Trim();
            password = password ?? string.Empty;
            apartmentNumber = (apartmentNumber ?? string.Empty).Trim();

            string formatError = CheckCredentialsFormat(login, password);
            if (formatError != null)
                return new AuthResult { Message = formatError };
            if (!IsValidLogin(login))
                return new AuthResult { Message = "Логин может содержать только латинские буквы, цифры, «_» и «-»." };
            if (!IsKnownRole(role))
                return new AuthResult { Message = "Выберите одну из ролей: администратор, оператор или пользователь." };
            if (role == UserRole && string.IsNullOrEmpty(apartmentNumber))
                return new AuthResult { Message = "Для роли «Пользователь» укажите квартиру." };

            // Локальный файл может содержать устаревшую запись от предыдущего запуска.
            // Если база доступна, занятость логина определяется только по базе.
            bool? inDatabase = DatabaseLoginExists(login);
            if (inDatabase == true ||
                (inDatabase == null && FindAccount(GetUsers(), login) != null))
                return new AuthResult { Message = "Логин уже занят. Выберите другой." };

            object apartmentId = FindApartmentId(apartmentNumber);
            if (!string.IsNullOrEmpty(apartmentNumber) && apartmentId == null)
                return new AuthResult { Message = "Выбранная квартира не найдена." };

            string hash = Hash(password);

            try
            {
                int rows = DataService.Execute(@"INSERT INTO dbo.Users_KURS
                        (Login, PasswordHash, Role, IsActive, ApartmentId)
                    VALUES (@login, @hash, @role, @active, @apartment)",
                    DataService.P("@login", login),
                    DataService.P("@hash", hash),
                    DataService.P("@role", role),
                    DataService.P("@active", isActive ? 1 : 0),
                    DataService.P("@apartment", apartmentId));
                if (rows > 0)
                {
                    RemoveLocalUser(login);
                    return new AuthResult { Success = true, Role = role, ApartmentNumber = apartmentNumber };
                }
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                return new AuthResult { Message = "Логин уже занят. Выберите другой." };
            }
            catch
            {
                // База данных недоступна — сохраняем запись локально.
            }

            UpsertLocalUser(login, hash, role, isActive, apartmentNumber);
            return new AuthResult { Success = true, Role = role, ApartmentNumber = apartmentNumber };
        }

        public static AuthResult UpdateUser(string oldLogin, string newLogin, string role, bool isActive,
            string newPassword, string apartmentNumber)
        {
            oldLogin = (oldLogin ?? string.Empty).Trim();
            newLogin = (newLogin ?? string.Empty).Trim();
            newPassword = newPassword ?? string.Empty;
            apartmentNumber = (apartmentNumber ?? string.Empty).Trim();

            string formatError = CheckCredentialsFormat(newLogin, newPassword.Length == 0 ? "123456" : newPassword);
            if (formatError != null && newPassword.Length > 0)
                return new AuthResult { Message = formatError };
            if (newLogin.Length < 4 || newLogin.Length > 14)
                return new AuthResult { Message = "Логин должен содержать от 4 до 14 символов." };
            if (!IsValidLogin(newLogin))
                return new AuthResult { Message = "Логин может содержать только латинские буквы, цифры, «_» и «-»." };
            if (!IsKnownRole(role))
                return new AuthResult { Message = "Выберите одну из ролей: администратор, оператор или пользователь." };
            if (role == UserRole && string.IsNullOrEmpty(apartmentNumber))
                return new AuthResult { Message = "Для роли «Пользователь» укажите квартиру." };

            object apartmentId = FindApartmentId(apartmentNumber);
            if (!string.IsNullOrEmpty(apartmentNumber) && apartmentId == null)
                return new AuthResult { Message = "Выбранная квартира не найдена." };

            List<UserAccount> users = GetUsers();
            UserAccount target = FindAccount(users, oldLogin);
            if (target == null)
                return new AuthResult { Message = "Учётная запись не найдена." };
            if (!string.Equals(oldLogin, newLogin, StringComparison.OrdinalIgnoreCase))
            {
                bool? inDatabase = DatabaseLoginExists(newLogin);
                if (inDatabase == true ||
                    (inDatabase == null && FindAccount(users, newLogin) != null))
                    return new AuthResult { Message = "Логин уже занят. Выберите другой." };
            }

            string hash = newPassword.Length > 0 ? Hash(newPassword) : target.PasswordHash;

            string sql = newPassword.Length > 0
                ? @"UPDATE dbo.Users_KURS SET Login=@newLogin, Role=@role, IsActive=@active,
                        ApartmentId=@apartment, PasswordHash=@hash WHERE Login=@oldLogin"
                : @"UPDATE dbo.Users_KURS SET Login=@newLogin, Role=@role, IsActive=@active,
                        ApartmentId=@apartment WHERE Login=@oldLogin";

            try
            {
                int rows = DataService.Execute(sql,
                    DataService.P("@oldLogin", oldLogin),
                    DataService.P("@newLogin", newLogin),
                    DataService.P("@role", role),
                    DataService.P("@active", isActive ? 1 : 0),
                    DataService.P("@apartment", apartmentId),
                    DataService.P("@hash", hash));
                if (rows > 0)
                {
                    RemoveLocalUser(oldLogin);
                    RemoveLocalUser(newLogin);
                    return new AuthResult { Success = true, Role = role, ApartmentNumber = apartmentNumber };
                }
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                return new AuthResult { Message = "Логин уже занят. Выберите другой." };
            }
            catch
            {
                // База данных недоступна — обновляем локальную запись.
            }

            if (!string.Equals(oldLogin, newLogin, StringComparison.OrdinalIgnoreCase))
                RemoveLocalUser(oldLogin);
            UpsertLocalUser(newLogin, hash, role, isActive, apartmentNumber);

            // Встроенную запись с прежним логином нужно отключить локальным правилом.
            if (target.Source == "Встроенная" && !string.Equals(oldLogin, newLogin, StringComparison.OrdinalIgnoreCase))
                UpsertLocalUser(oldLogin, string.Empty, target.Role, false, target.ApartmentNumber);

            return new AuthResult { Success = true, Role = role, ApartmentNumber = apartmentNumber };
        }

        public static AuthResult DeleteUser(string login)
        {
            login = (login ?? string.Empty).Trim();
            UserAccount target = FindAccount(GetUsers(), login);
            if (target == null)
                return new AuthResult { Message = "Учётная запись не найдена." };

            try
            {
                int rows = DataService.Execute("DELETE FROM dbo.Users_KURS WHERE Login=@login",
                    DataService.P("@login", login));
                if (rows > 0)
                {
                    RemoveLocalUser(login);
                    return new AuthResult { Success = true };
                }
            }
            catch
            {
                // База данных недоступна — удаляем локальную запись.
            }

            RemoveLocalUser(login);
            // Встроенную запись нужно отключить: иначе она появится снова.
            if (target.Source == "Встроенная")
                UpsertLocalUser(login, string.Empty, target.Role, false, target.ApartmentNumber);
            return new AuthResult { Success = true };
        }

        internal static UserAccount FindAccount(List<UserAccount> users, string login)
        {
            foreach (UserAccount user in users)
                if (string.Equals(user.Login, login, StringComparison.OrdinalIgnoreCase))
                    return user;
            return null;
        }

        private static string CheckCredentialsFormat(string login, string password)
        {
            if (login.Length < 4 || login.Length > 14)
                return "Логин должен содержать от 4 до 14 символов.";
            if (password.Length < 6 || password.Length > 14)
                return "Пароль должен содержать от 6 до 14 символов.";
            return null;
        }

        private static bool IsValidLogin(string login)
        {
            foreach (char c in login)
            {
                bool letter = (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
                bool digit = c >= '0' && c <= '9';
                if (!letter && !digit && c != '_' && c != '-')
                    return false;
            }
            return true;
        }

        private static bool IsKnownRole(string role)
        {
            return role == AdminRole || role == OperatorRole || role == UserRole;
        }

        private static string Hash(string password)
        {
            byte[] bytes = Encoding.UTF8.GetBytes("KURS:" + password);
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", string.Empty).ToLowerInvariant();
        }

        private static string BuiltInHash(string login)
        {
            if (login == "admin")
                return "2069acc3c724c507f5c2b6602ea6de073bdc9db132ba24aa060542f368133cd0";
            if (login == "operator")
                return "324cf413d97a00769abc2cbb669b12e3d194b930e8195d060d1b76f1d9aa607d";
            if (login == "user")
                return "6c423d78a4a210246edce5cd111e13db8b824bb47136e0e77de9052d9b7bf7ad";
            return null;
        }

        private static string BuiltInRole(string login)
        {
            if (login == "admin") return AdminRole;
            if (login == "operator") return OperatorRole;
            return UserRole;
        }

        private static List<LocalUser> ReadLocalUsers()
        {
            var result = new List<LocalUser>();
            string path = LocalStorePath;
            if (!File.Exists(path))
                return result;

            try
            {
                foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string[] parts = line.Split('|');
                    if (parts.Length < 3)
                        continue;
                    bool active = parts.Length < 4 || parts[3] != "0";
                    string apartment = parts.Length >= 5 ? parts[4] : string.Empty;
                    if (string.IsNullOrEmpty(apartment) && parts[2] == UserRole)
                        apartment = "101";
                    result.Add(new LocalUser
                    {
                        Login = parts[0],
                        PasswordHash = parts[1],
                        Role = IsKnownRole(parts[2]) ? parts[2] : UserRole,
                        IsActive = active,
                        ApartmentNumber = apartment
                    });
                }
            }
            catch
            {
                // Повреждённый локальный файл игнорируется.
            }
            return result;
        }

        private static void UpsertLocalUser(string login, string hash, string role, bool active, string apartmentNumber)
        {
            var users = ReadLocalUsers();
            LocalUser existing = null;
            foreach (LocalUser user in users)
                if (user.Login == login) { existing = user; break; }

            if (existing == null)
            {
                existing = new LocalUser { Login = login };
                users.Add(existing);
            }
            existing.PasswordHash = hash;
            existing.Role = role;
            existing.IsActive = active;
            existing.ApartmentNumber = (apartmentNumber ?? string.Empty).Trim();

            WriteLocalUsers(users);
        }

        private static void RemoveLocalUser(string login)
        {
            var users = ReadLocalUsers();
            var kept = new List<LocalUser>();
            foreach (LocalUser user in users)
                if (user.Login != login) kept.Add(user);
            WriteLocalUsers(kept);
        }

        private static void WriteLocalUsers(List<LocalUser> users)
        {
            string path = LocalStorePath;
            string directory = Path.GetDirectoryName(path);
            if (!Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            var lines = new List<string>();
            foreach (LocalUser user in users)
                lines.Add(user.Login + "|" + user.PasswordHash + "|" + user.Role + "|"
                    + (user.IsActive ? "1" : "0") + "|" + (user.ApartmentNumber ?? string.Empty));
            File.WriteAllLines(path, lines, new UTF8Encoding(false));
        }
    }
}
