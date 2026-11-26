using System.Collections.Generic;

namespace KursovayaApi.Models
{
    /// <summary>
    /// Запрос к базе данных через API: текст команды и параметры.
    /// </summary>
    public class DataRequest
    {
        public string Sql { get; set; }
        public List<DataParameter> Parameters { get; set; }
    }

    public class DataParameter
    {
        public string Name { get; set; }
        public object Value { get; set; }
    }

    /// <summary>
    /// Ответ с таблицей: тип каждого столбца передаётся явно, чтобы клиент
    /// мог восстановить DataTable с исходными типами данных.
    /// </summary>
    public class TableResponse
    {
        public List<ColumnInfo> Columns { get; set; }
        public List<List<object>> Rows { get; set; }
    }

    public class ColumnInfo
    {
        public string Name { get; set; }
        public string Type { get; set; }
    }
}
