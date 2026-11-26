using System;
using System.Globalization;
using KursovayaApi.Entities;

namespace KursovayaApi.Models
{
    /// <summary>
    /// Response Model для квартир: подготовка данных для JSON-ответа.
    /// </summary>
    public class ResponseApartment
    {
        private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

        public ResponseApartment(Apartments_KURS item)
        {
            id = item.Id.ToString("D5");
            number_owner = $"{item.Number} - {item.Owner}";
            area_formatted = item.Area.ToString("N2", Ru);
            residents = item.Residents;
            tenants = string.IsNullOrWhiteSpace(item.Tenants) ? item.Owner : item.Tenants;
        }

        public string id { get; set; }
        public string number_owner { get; set; }
        public string area_formatted { get; set; }
        public int residents { get; set; }
        public string tenants { get; set; }
    }

    public class ResponseUser
    {
        public ResponseUser(Users_KURS item)
        {
            id = item.Id.ToString("D5");
            login = item.Login;
            role = item.Role;
            is_active = item.IsActive;
            apartment_number = item.Apartments_KURS == null ? "" : item.Apartments_KURS.Number;
        }

        public string id { get; set; }
        public string login { get; set; }
        public string role { get; set; }
        public bool is_active { get; set; }
        public string apartment_number { get; set; }
    }

    public class ResponseResource
    {
        public ResponseResource(Resources_KURS item)
        {
            id = item.Id.ToString("D5");
            name = item.Name;
            unit = item.Unit;
        }

        public string id { get; set; }
        public string name { get; set; }
        public string unit { get; set; }
    }

    public class ResponseMeter
    {
        private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

        public ResponseMeter(Meters_KURS item)
        {
            id = item.Id.ToString("D5");
            apartment_number = item.Apartments_KURS == null ? "" : item.Apartments_KURS.Number;
            resource_name = item.Resources_KURS == null ? "" : item.Resources_KURS.Name;
            serial_number = item.SerialNumber;
            formatted_date = item.InstallDate.ToString("dd.MM.yyyy", Ru);
        }

        public string id { get; set; }
        public string apartment_number { get; set; }
        public string resource_name { get; set; }
        public string serial_number { get; set; }
        public string formatted_date { get; set; }
    }

    public class ResponseReading
    {
        private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

        public ResponseReading(Readings_KURS item)
        {
            id = item.Id.ToString("D5");
            apartment_number = item.Meters_KURS == null || item.Meters_KURS.Apartments_KURS == null
                ? "" : item.Meters_KURS.Apartments_KURS.Number;
            resource_name = item.Meters_KURS == null || item.Meters_KURS.Resources_KURS == null
                ? "" : item.Meters_KURS.Resources_KURS.Name;
            formatted_date = item.ReadingDate.ToString("dd.MM.yyyy", Ru);
            value_formatted = item.Value.ToString("N3", Ru);
        }

        public string id { get; set; }
        public string apartment_number { get; set; }
        public string resource_name { get; set; }
        public string formatted_date { get; set; }
        public string value_formatted { get; set; }
    }

    public class ResponseTariff
    {
        private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

        public ResponseTariff(Tariffs_KURS item)
        {
            id = item.Id.ToString("D5");
            resource_name = item.Resources_KURS == null ? "" : item.Resources_KURS.Name;
            price_formatted = item.Price.ToString("N2", Ru);
            formatted_date = item.EffectiveDate.ToString("dd.MM.yyyy", Ru);
        }

        public string id { get; set; }
        public string resource_name { get; set; }
        public string price_formatted { get; set; }
        public string formatted_date { get; set; }
    }
}
