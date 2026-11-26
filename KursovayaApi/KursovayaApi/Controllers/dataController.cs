using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.EntityClient;
using System.Data.SqlClient;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using Newtonsoft.Json.Linq;
using KursovayaApi.Models;

namespace KursovayaApi.Controllers
{
    /// <summary>
    /// Универсальный контроллер данных, через который WPF-приложение
    /// получает доступ к базе данных (без прямого подключения к СУБД).
    /// </summary>
    [RoutePrefix("api/data")]
    public class dataController : ApiController
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private static string ConnectionString
        {
            get
            {
                string entity = ConfigurationManager.ConnectionStrings["KursDbEntities"]?.ConnectionString;
                if (!string.IsNullOrWhiteSpace(entity))
                {
                    var builder = new EntityConnectionStringBuilder(entity);
                    return builder.ProviderConnectionString;
                }
                return ConfigurationManager.ConnectionStrings["EnergyKursDb"]?.ConnectionString;
            }
        }

        // GET: api/data/ping
        [HttpGet]
        [Route("ping")]
        public IHttpActionResult Ping()
        {
            try
            {
                using (var connection = new SqlConnection(ConnectionString))
                {
                    connection.Open();
                    return Ok(new { status = "ok" });
                }
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { error = "Ошибка подключения к базе данных", detail = ex.Message });
            }
        }

        // POST: api/data/query
        [HttpPost]
        [Route("query")]
        public IHttpActionResult Query(DataRequest request)
        {
            try
            {
                using (var connection = new SqlConnection(ConnectionString))
                using (var command = new SqlCommand(request.Sql, connection))
                {
                    AddParameters(command, request);
                    var table = new DataTable();
                    using (var adapter = new SqlDataAdapter(command))
                        adapter.Fill(table);
                    return Ok(ToResponse(table));
                }
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { error = "Ошибка подключения к базе данных", detail = ex.Message });
            }
        }

        // POST: api/data/scalar
        [HttpPost]
        [Route("scalar")]
        public IHttpActionResult Scalar(DataRequest request)
        {
            try
            {
                using (var connection = new SqlConnection(ConnectionString))
                using (var command = new SqlCommand(request.Sql, connection))
                {
                    AddParameters(command, request);
                    connection.Open();
                    object value = command.ExecuteScalar();
                    return Ok(new { value = Normalize(value) });
                }
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { error = "Ошибка подключения к базе данных", detail = ex.Message });
            }
        }

        // POST: api/data/execute
        [HttpPost]
        [Route("execute")]
        public IHttpActionResult Execute(DataRequest request)
        {
            try
            {
                using (var connection = new SqlConnection(ConnectionString))
                using (var command = new SqlCommand(request.Sql, connection))
                {
                    AddParameters(command, request);
                    connection.Open();
                    int affected = command.ExecuteNonQuery();
                    return Ok(new { affected = affected });
                }
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { error = "Ошибка подключения к базе данных", detail = ex.Message });
            }
        }

        private static void AddParameters(SqlCommand command, DataRequest request)
        {
            if (request.Parameters == null)
                return;
            foreach (DataParameter parameter in request.Parameters)
                command.Parameters.AddWithValue(parameter.Name, Normalize(parameter.Value) ?? DBNull.Value);
        }

        private static object Normalize(object value)
        {
            if (value is JValue)
                value = ((JValue)value).Value;
            if (value == null || value == DBNull.Value)
                return null;
            if (value is DateTime)
                return ((DateTime)value).ToString("yyyy-MM-ddTHH:mm:ss", Inv);
            if (value is decimal || value is double || value is float)
                return Convert.ToDecimal(value, Inv);
            if (value is bool)
                return (bool)value ? 1 : 0;
            return value;
        }

        private static TableResponse ToResponse(DataTable table)
        {
            var result = new TableResponse
            {
                Columns = new List<ColumnInfo>(),
                Rows = new List<List<object>>()
            };

            foreach (DataColumn column in table.Columns)
                result.Columns.Add(new ColumnInfo
                {
                    Name = column.ColumnName,
                    Type = column.DataType.FullName
                });

            foreach (DataRow row in table.Rows)
            {
                var values = new List<object>();
                foreach (DataColumn column in table.Columns)
                    values.Add(Normalize(row[column]));
                result.Rows.Add(values);
            }
            return result;
        }
    }
}
