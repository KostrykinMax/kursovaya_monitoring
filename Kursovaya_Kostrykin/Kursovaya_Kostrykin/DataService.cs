using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Globalization;
using System.Net.Http;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Kursovaya_Kostrykin
{
    /// <summary>
    /// Параметр SQL-команды, передаваемый на API в виде JSON.
    /// </summary>
    internal sealed class ApiParameter
    {
        public string Name { get; set; }
        public object Value { get; set; }
    }

    internal sealed class ApiColumn
    {
        public string Name { get; set; }
        public string Type { get; set; }
    }

    internal sealed class ApiTable
    {
        public List<ApiColumn> Columns { get; set; }
        public List<List<object>> Rows { get; set; }
    }

    /// <summary>
    /// Доступ к данным через веб-API. Клиент не подключается к базе данных напрямую:
    /// все команды отправляются на сервер Web API и выполняются им.
    /// </summary>
    internal static class DataService
    {
        private static readonly HttpClient Client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>
        /// Базовый адрес развёрнутого API (совпадает с адресом из инструкции).
        /// </summary>
        public static string ConnectionString => ApiBaseUrl;

        private static string ApiBaseUrl
        {
            get
            {
                string url = ConfigurationManager.AppSettings["ApiBaseUrl"];
                return string.IsNullOrWhiteSpace(url) ? "http://localhost:52752/" : url;
            }
        }

        public static ApiParameter P(string name, object value)
        {
            return new ApiParameter { Name = name, Value = value ?? DBNull.Value };
        }

        public static DataTable Query(string sql, params ApiParameter[] parameters)
        {
            ApiTable response = Post<ApiTable>("query", sql, parameters);
            var table = new DataTable();

            if (response.Columns != null)
                foreach (ApiColumn column in response.Columns)
                {
                    Type type = Type.GetType(column.Type) ?? typeof(string);
                    table.Columns.Add(column.Name, type);
                }

            if (response.Rows != null)
                foreach (List<object> values in response.Rows)
                {
                    DataRow row = table.NewRow();
                    for (int i = 0; i < table.Columns.Count && i < values.Count; i++)
                        row[i] = ConvertValue(values[i], table.Columns[i].DataType);
                    table.Rows.Add(row);
                }
            return table;
        }

        public static object Scalar(string sql, params ApiParameter[] parameters)
        {
            string json = PostString("scalar", sql, parameters);
            JObject response = JObject.Parse(json);
            JToken value = response["value"];
            if (value == null || value.Type == JTokenType.Null)
                return DBNull.Value;
            object raw = value is JValue ? ((JValue)value).Value : value.ToString();
            if (raw is string)
            {
                DateTime date;
                if (DateTime.TryParse((string)raw, Inv, DateTimeStyles.None, out date) &&
                    ((string)raw).Length >= 10 && ((string)raw).Substring(4, 1) == "-")
                    return date;
                decimal number;
                if (decimal.TryParse((string)raw, NumberStyles.Any, Inv, out number) &&
                    ((string)raw).IndexOf('.') >= 0)
                    return number;
            }
            return raw ?? DBNull.Value;
        }

        public static int Execute(string sql, params ApiParameter[] parameters)
        {
            string json = PostString("execute", sql, parameters);
            return JObject.Parse(json)["affected"].Value<int>();
        }

        public static bool TestConnection()
        {
            try
            {
                HttpResponseMessage response = Client.GetAsync(ApiBaseUrl.TrimEnd('/') + "/api/data/ping")
                    .GetAwaiter().GetResult();
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        public static bool ColumnExists(string tableName, string columnName)
        {
            object value = Scalar(@"SELECT COUNT(*) FROM INFORMATION_SCHEMA.COLUMNS
                 WHERE TABLE_NAME = @table AND COLUMN_NAME = @column",
                 P("@table", tableName), P("@column", columnName));
            return value != null && value != DBNull.Value && Convert.ToInt32(value) > 0;
        }

        public static string Safe(string value)
        {
            return (value ?? string.Empty).Replace("'", "''");
        }

        private static T Post<T>(string action, string sql, ApiParameter[] parameters)
        {
            return JsonConvert.DeserializeObject<T>(PostString(action, sql, parameters));
        }

        private static string PostString(string action, string sql, ApiParameter[] parameters)
        {
            var payload = new
            {
                sql = sql,
                parameters = parameters ?? new ApiParameter[0]
            };
            string json = JsonConvert.SerializeObject(payload);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            HttpResponseMessage response = Client.PostAsync(
                ApiBaseUrl.TrimEnd('/') + "/api/data/" + action, content).GetAwaiter().GetResult();
            string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();

            if (!response.IsSuccessStatusCode)
            {
                string message = body;
                try
                {
                    JObject error = JObject.Parse(body);
                    message = error["detail"]?.ToString() ?? error["error"]?.ToString() ?? body;
                }
                catch
                {
                    // оставляем исходный текст ответа
                }
                throw new InvalidOperationException("API: " + message);
            }
            return body;
        }

        private static object ConvertValue(object value, Type target)
        {
            if (value is JValue)
                value = ((JValue)value).Value;
            if (value == null || value == DBNull.Value)
                return DBNull.Value;
            if (target == typeof(DateTime))
                return Convert.ToDateTime(value, Inv);
            if (target == typeof(decimal))
                return Convert.ToDecimal(value, Inv);
            if (target == typeof(int) || target == typeof(long) || target == typeof(short) ||
                target == typeof(byte) || target == typeof(double) || target == typeof(float) ||
                target == typeof(bool))
                return Convert.ChangeType(value, target, Inv);
            return Convert.ToString(value, Inv);
        }
    }
}
