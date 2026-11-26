using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Data.SqlClient;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Kursovaya_Kostrykin
{
    public class ComboItem
    {
        public string Key { get; set; }
        public string Value { get; set; }
    }

    public class ConsumptionBar
    {
        public string Label { get; set; }
        public string ValueText { get; set; }
        public double BarHeight { get; set; }
        public Brush ColorBrush { get; set; }
    }

    public partial class MainWindow : Window
    {
        private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");
        private readonly string _screenshotDir;
        private readonly DateTime _monthStart = new DateTime(2026, 9, 1);
        private readonly DateTime _monthEnd = new DateTime(2026, 10, 1);

        private DataTable _apartments;
        private DataTable _meters;
        private DataTable _readings;
        private DataTable _tariffs;
        private DataTable _resources;
        private readonly ObservableCollection<ConsumptionBar> _bars = new ObservableCollection<ConsumptionBar>();

        private static string ApartmentFilterValue =>
            App.IsApartmentScoped ? App.CurrentApartmentNumber : string.Empty;

        public MainWindow()
            : this(null)
        {
        }

        public MainWindow(string screenshotDir)
        {
            InitializeComponent();
            _screenshotDir = screenshotDir;
            SetDateDefaults();
            BarsList.ItemsSource = _bars;
            UpdateRoleText();

            bool connected = DataService.TestConnection();
            if (connected)
                LoadData();
            else if (screenshotDir == null)
                MessageBox.Show("Не удалось подключиться к базе данных. Проверьте сеть и строку подключения.",
                    "Энергоучёт", MessageBoxButton.OK, MessageBoxImage.Warning);

            ApplyPermissions();
            LoadUsers();

            if (_screenshotDir != null)
                Loaded += MainWindow_Loaded;
        }

        private void SetDateDefaults()
        {
            DpFrom.SelectedDate = new DateTime(2026, 9, 1);
            DpTo.SelectedDate = new DateTime(2026, 9, 30);
            DpReportFrom.SelectedDate = new DateTime(2026, 9, 1);
            DpReportTo.SelectedDate = new DateTime(2026, 10, 31);
            HeaderPeriod.Text = "Период: сентябрь 2026";
        }

        private void UpdateRoleText()
        {
            HeaderRole.Text = "Роль: " + App.CurrentRole;
            bool scoped = App.IsApartmentScoped;
            HeaderApartment.Visibility = scoped ? Visibility.Visible : Visibility.Collapsed;
            HeaderApartment.Text = scoped ? "Квартира: " + App.CurrentApartmentNumber : "";
        }

        private void ApplyPermissions()
        {
            bool admin = App.IsAdmin;
            bool operatorRole = App.CurrentRole == "Оператор";

            BtnAddApartment.IsEnabled = admin;
            BtnEditApartment.IsEnabled = admin;
            BtnDeleteApartment.IsEnabled = admin;
            BtnAddMeter.IsEnabled = admin;
            BtnEditMeter.IsEnabled = admin;
            BtnDeleteMeter.IsEnabled = admin;

            BtnAddReading.IsEnabled = admin || operatorRole;
            BtnEditReading.IsEnabled = admin || operatorRole;
            BtnDeleteReading.IsEnabled = admin;

            BtnAddTariff.IsEnabled = admin;
            BtnEditTariff.IsEnabled = admin;
            BtnDeleteTariff.IsEnabled = admin;

            Nav5.IsEnabled = admin;
            UsersTab.Visibility = admin ? Visibility.Visible : Visibility.Collapsed;
            BtnAddUser.IsEnabled = admin;
            BtnEditUser.IsEnabled = admin;
            BtnAssignRole.IsEnabled = admin;
            BtnDeleteUser.IsEnabled = admin;

            bool scoped = App.IsApartmentScoped;
            CbApartmentFilter.IsEnabled = !scoped;
            CbReportApartment.IsEnabled = !scoped;

            Visibility editVisibility = scoped ? Visibility.Collapsed : Visibility.Visible;
            BtnAddApartment.Visibility = editVisibility;
            BtnEditApartment.Visibility = editVisibility;
            BtnDeleteApartment.Visibility = editVisibility;
            BtnAddMeter.Visibility = editVisibility;
            BtnEditMeter.Visibility = editVisibility;
            BtnDeleteMeter.Visibility = editVisibility;
            BtnAddReading.Visibility = editVisibility;
            BtnEditReading.Visibility = editVisibility;
            BtnDeleteReading.Visibility = editVisibility;
            BtnAddTariff.Visibility = editVisibility;
            BtnEditTariff.Visibility = editVisibility;
            BtnDeleteTariff.Visibility = editVisibility;
        }

        private void LoadUsers()
        {
            DgUsers.ItemsSource = AuthService.GetUsers();
        }

        private void LoadData()
        {
            try
            {
                _resources = DataService.Query("SELECT Id, Name, Unit FROM dbo.Resources_KURS ORDER BY Id");
                _apartments = AuthService.GetApartments();
                _meters = DataService.Query(@"SELECT m.Id, m.ApartmentId, a.Number AS ApartmentNumber,
                        r.Name AS ResourceName, m.SerialNumber, m.InstallDate
                    FROM dbo.Meters_KURS m
                    JOIN dbo.Apartments_KURS a ON a.Id = m.ApartmentId
                    JOIN dbo.Resources_KURS r ON r.Id = m.ResourceId
                    ORDER BY a.Number, r.Name");
                _readings = DataService.Query(@"SELECT rd.Id, rd.MeterId, a.Number AS ApartmentNumber,
                        r.Name AS ResourceName, rd.ReadingDate, rd.Value,
                        rd.Value - LAG(rd.Value) OVER (PARTITION BY rd.MeterId ORDER BY rd.ReadingDate) AS Usage
                    FROM dbo.Readings_KURS rd
                    JOIN dbo.Meters_KURS m ON m.Id = rd.MeterId
                    JOIN dbo.Apartments_KURS a ON a.Id = m.ApartmentId
                    JOIN dbo.Resources_KURS r ON r.Id = m.ResourceId
                    ORDER BY rd.ReadingDate DESC, a.Number, r.Name");
                _tariffs = DataService.Query(@"SELECT t.Id, r.Name AS ResourceName, t.Price, t.EffectiveDate
                    FROM dbo.Tariffs_KURS t
                    JOIN dbo.Resources_KURS r ON r.Id = t.ResourceId
                    ORDER BY r.Name, t.EffectiveDate DESC");

                string apartment = ApartmentFilterValue;
                string safeApartment = DataService.Safe(apartment);
                _apartments.DefaultView.RowFilter = string.IsNullOrEmpty(apartment)
                    ? "" : "Number = '" + safeApartment + "'";
                _meters.DefaultView.RowFilter = string.IsNullOrEmpty(apartment)
                    ? "" : "ApartmentNumber = '" + safeApartment + "'";
                _readings.DefaultView.RowFilter = string.IsNullOrEmpty(apartment)
                    ? "" : "ApartmentNumber = '" + safeApartment + "'";

                DgApartments.ItemsSource = _apartments.DefaultView;
                DgMeters.ItemsSource = _meters.DefaultView;
                DgReadings.ItemsSource = _readings.DefaultView;
                DgTariffs.ItemsSource = _tariffs.DefaultView;

                var apartmentItems = new List<ComboItem>();
                if (!string.IsNullOrEmpty(apartment))
                    apartmentItems.Add(new ComboItem { Key = apartment, Value = "Квартира " + apartment });
                else
                {
                    apartmentItems.Add(new ComboItem { Key = "", Value = "Все квартиры" });
                    foreach (DataRow row in _apartments.Rows)
                        apartmentItems.Add(new ComboItem { Key = row["Number"].ToString(), Value = row["Number"].ToString() });
                }

                CbApartmentFilter.DisplayMemberPath = "Value";
                CbApartmentFilter.SelectedValuePath = "Key";
                CbApartmentFilter.ItemsSource = apartmentItems;
                CbApartmentFilter.SelectedIndex = 0;

                CbReportApartment.DisplayMemberPath = "Value";
                CbReportApartment.SelectedValuePath = "Key";
                CbReportApartment.ItemsSource = apartmentItems;
                CbReportApartment.SelectedIndex = 0;

                CbResourceFilter.ItemsSource = _resources.DefaultView;
                CbResourceFilter.SelectedIndex = 0;

                LoadDashboard();
                ApplyFilter();
                BuildReport();
                LoadApartmentInfo();
            }
            catch (Exception ex)
            {
                if (_screenshotDir == null)
                    MessageBox.Show(ex.Message, "Ошибка загрузки данных", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LoadDashboard()
        {
            string apartment = ApartmentFilterValue;

            int apartmentCount = string.IsNullOrEmpty(apartment)
                ? Convert.ToInt32(DataService.Scalar("SELECT COUNT(*) FROM dbo.Apartments_KURS"))
                : 1;
            KpiApartments.Text = apartmentCount.ToString(Ru);
            KpiMeters.Text = (_meters == null ? 0 : _meters.DefaultView.Count).ToString(Ru);
            KpiReadings.Text = (_readings == null ? 0 : _readings.DefaultView.Count).ToString(Ru);

            object amount = DataService.Scalar(@"SELECT ISNULL(SUM(Amount), 0)
                FROM dbo.v_Payments_KURS
                WHERE ReadingDate >= @from AND ReadingDate < @to
                  AND (@apartment = '' OR ApartmentNumber = @apartment)",
                DataService.P("@from", _monthStart), DataService.P("@to", _monthEnd),
                DataService.P("@apartment", apartment));
            KpiAmount.Text = FormatDecimal(Convert.ToDecimal(amount), "N2");

            DataTable usage = DataService.Query(@"SELECT ResourceName, SUM(Usage) AS Usage
                FROM dbo.v_Payments_KURS
                WHERE ReadingDate >= @from AND ReadingDate < @to
                  AND (@apartment = '' OR ApartmentNumber = @apartment)
                GROUP BY ResourceName
                ORDER BY ResourceName",
                DataService.P("@from", _monthStart), DataService.P("@to", _monthEnd),
                DataService.P("@apartment", apartment));

            double max = 0;
            foreach (DataRow row in usage.Rows)
                if (row["Usage"] != DBNull.Value)
                    max = Math.Max(max, Convert.ToDouble(row["Usage"]));

            _bars.Clear();
            foreach (DataRow row in usage.Rows)
            {
                string name = row["ResourceName"].ToString();
                double value = row["Usage"] == DBNull.Value ? 0 : Convert.ToDouble(row["Usage"]);
                double height = max <= 0 ? 12 : 50 + value / max * 230;
                _bars.Add(new ConsumptionBar
                {
                    Label = name,
                    ValueText = FormatDecimal(Convert.ToDecimal(value), "N1"),
                    BarHeight = height,
                    ColorBrush = ResourceBrush(name)
                });
            }

            DataTable last = DataService.Query(@"SELECT TOP 8 a.Number AS ApartmentNumber, r.Name AS ResourceName,
                    rd.ReadingDate, rd.Value
                FROM dbo.Readings_KURS rd
                JOIN dbo.Meters_KURS m ON m.Id = rd.MeterId
                JOIN dbo.Apartments_KURS a ON a.Id = m.ApartmentId
                JOIN dbo.Resources_KURS r ON r.Id = m.ResourceId
                WHERE (@apartment = '' OR a.Number = @apartment)
                ORDER BY rd.ReadingDate DESC, a.Number",
                DataService.P("@apartment", apartment));
            LastReadingsGrid.ItemsSource = last.DefaultView;
        }

        private void LoadApartmentInfo()
        {
            if (!App.IsApartmentScoped)
            {
                MyApartmentPanel.Visibility = Visibility.Collapsed;
                return;
            }

            DataRow info = AuthService.GetApartmentInfo(App.CurrentApartmentNumber);
            if (info == null)
            {
                MyApartmentPanel.Visibility = Visibility.Collapsed;
                return;
            }

            string owner = info["Owner"].ToString();
            string tenants = info["Tenants"].ToString();
            if (string.IsNullOrWhiteSpace(tenants))
                tenants = owner;

            MyApartmentNumber.Text = info["Number"].ToString();
            MyApartmentArea.Text = FormatDecimal(Convert.ToDecimal(info["Area"]), "N2");
            MyApartmentResidents.Text = info["Residents"].ToString();
            MyApartmentOwner.Text = string.IsNullOrWhiteSpace(owner) ? "—" : owner;
            MyApartmentTenants.Text = string.IsNullOrWhiteSpace(tenants) ? "—" : tenants;
            MyApartmentPanel.Visibility = Visibility.Visible;
        }

        private static Brush ResourceBrush(string name)
        {
            switch (name)
            {
                case "Электроэнергия": return new SolidColorBrush(Color.FromRgb(62, 124, 154));
                case "Холодная вода": return new SolidColorBrush(Color.FromRgb(79, 156, 156));
                case "Отопление": return new SolidColorBrush(Color.FromRgb(181, 116, 86));
                default: return new SolidColorBrush(Color.FromRgb(62, 124, 154));
            }
        }

        private void Nav_Click(object sender, RoutedEventArgs e)
        {
            var button = (Button)sender;
            int index;
            if (!int.TryParse(button.Tag.ToString(), out index))
                return;
            MainTabs.SelectedIndex = index;
            HighlightNav(index);
        }

        private void HighlightNav(int selected)
        {
            Button[] buttons = { Nav0, Nav1, Nav2, Nav3, Nav4, Nav5 };
            for (int i = 0; i < buttons.Length; i++)
            {
                bool active = i == selected;
                buttons[i].Background = active ? (Brush)FindResource("AccentSoftBrush") : Brushes.Transparent;
                buttons[i].BorderBrush = active ? (Brush)FindResource("AccentBrush") : (Brush)FindResource("SoftLineBrush");
                buttons[i].Foreground = active ? (Brush)FindResource("AccentDeepBrush") : (Brush)FindResource("TextBrush");
                buttons[i].FontWeight = active ? FontWeights.Bold : FontWeights.Normal;
            }
        }

        private void ApplyFilter_Click(object sender, RoutedEventArgs e)
        {
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            if (_readings == null)
                return;

            var conditions = new List<string>();
            string apartment = ApartmentFilterValue;
            if (string.IsNullOrEmpty(apartment))
                apartment = CbApartmentFilter.SelectedValue == null ? "" : CbApartmentFilter.SelectedValue.ToString();
            if (!string.IsNullOrEmpty(apartment))
                conditions.Add("ApartmentNumber = '" + DataService.Safe(apartment) + "'");

            if (CbResourceFilter.SelectedItem is DataRowView resource)
                conditions.Add("ResourceName = '" + DataService.Safe(resource["Name"].ToString()) + "'");

            if (DpFrom.SelectedDate.HasValue)
                conditions.Add("ReadingDate >= #" + DpFrom.SelectedDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "#");
            if (DpTo.SelectedDate.HasValue)
                conditions.Add("ReadingDate <= #" + DpTo.SelectedDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "#");

            _readings.DefaultView.RowFilter = conditions.Count == 0 ? "" : string.Join(" AND ", conditions);
            FilterInfo.Text = "Найдено записей: " + _readings.DefaultView.Count;
        }

        private void BuildReport_Click(object sender, RoutedEventArgs e)
        {
            BuildReport();
        }

        private void BuildReport()
        {
            if (DpReportFrom.SelectedDate == null || DpReportTo.SelectedDate == null)
                return;

            string apartment = ApartmentFilterValue;
            if (string.IsNullOrEmpty(apartment))
                apartment = CbReportApartment.SelectedValue == null ? "" : CbReportApartment.SelectedValue.ToString();
            DataTable report = DataService.Query(@"SELECT ApartmentNumber, ResourceName, Unit, ReadingDate,
                    Reading, Usage, Price, Amount
                FROM dbo.v_Payments_KURS
                WHERE ReadingDate >= @from AND ReadingDate <= @to
                  AND (@apartment = '' OR ApartmentNumber = @apartment)
                ORDER BY ReadingDate DESC, ApartmentNumber, ResourceName",
                DataService.P("@from", DpReportFrom.SelectedDate.Value.Date),
                DataService.P("@to", DpReportTo.SelectedDate.Value.Date),
                DataService.P("@apartment", apartment));

            DgReport.ItemsSource = report.DefaultView;
            decimal total = 0;
            foreach (DataRow row in report.Rows)
                if (row["Amount"] != DBNull.Value)
                    total += Convert.ToDecimal(row["Amount"]);
            ReportTotal.Text = FormatDecimal(total, "N2");
        }

        private void ExportReport_Click(object sender, RoutedEventArgs e)
        {
            DataView view = DgReport.ItemsSource as DataView;
            if (view == null || view.Count == 0)
            {
                MessageBox.Show("Сначала сформируйте отчёт с записями.", "Экспорт", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sb = new StringBuilder();
            sb.AppendLine("Квартира;Ресурс;Ед.;Дата;Расход;Цена;Сумма");
            foreach (DataRowView item in view)
            {
                sb.Append(item["ApartmentNumber"]).Append(';')
                  .Append(item["ResourceName"]).Append(';')
                  .Append(item["Unit"]).Append(';')
                  .Append(Convert.ToDateTime(item["ReadingDate"]).ToString("dd.MM.yyyy")).Append(';')
                  .Append(FormatDecimal(Convert.ToDecimal(item["Usage"]), "N3")).Append(';')
                  .Append(FormatDecimal(Convert.ToDecimal(item["Price"]), "N2")).Append(';')
                  .Append(FormatDecimal(Convert.ToDecimal(item["Amount"]), "N2")).AppendLine();
            }

            string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
                "otchet_energouchyot_" + DateTime.Now.ToString("yyyyMMdd_HHmm") + ".csv");
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            MessageBox.Show("Отчёт сохранён: " + path, "Экспорт", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private static string FormatDecimal(decimal value, string format)
        {
            return value.ToString(format, Ru);
        }

        private static bool TryDecimal(string text, out decimal value)
        {
            return decimal.TryParse(text, NumberStyles.Any, Ru, out value)
                || decimal.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
        }

        private static bool TryDate(string text, out DateTime value)
        {
            return DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                       DateTimeStyles.None, out value)
                || DateTime.TryParse(text, Ru, DateTimeStyles.None, out value);
        }

        private static bool Ask(List<EditField> fields, string title, string hint)
        {
            var dialog = new EditDialog(title, hint, fields);
            return dialog.ShowDialog() == true;
        }

        private static object SelectedId(DataGrid grid)
        {
            DataRowView row = grid.SelectedItem as DataRowView;
            return row == null ? null : row["Id"];
        }

        private static DataRowView SelectedRow(DataGrid grid)
        {
            return grid.SelectedItem as DataRowView;
        }

        private void CheckSelection(DataGrid grid)
        {
            if (grid.SelectedItem == null)
                MessageBox.Show("Выберите запись в таблице.", "Энергоучёт", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void AddApartment_Click(object sender, RoutedEventArgs e)
        {
            var fields = new List<EditField>
            {
                new EditField { Label = "Номер квартиры", Value = "" },
                new EditField { Label = "Площадь, м²", Value = "50,00" },
                new EditField { Label = "Количество жильцов", Value = "2" },
                new EditField { Label = "Собственник", Value = "" },
                new EditField { Label = "Жильцы (через запятую)", Value = "" }
            };
            if (!Ask(fields, "НОВАЯ КВАРТИРА", "Заполните данные квартиры. Номер должен быть уникальным."))
                return;

            decimal area;
            int residents;
            if (!TryDecimal(fields[1].Value, out area) || !int.TryParse(fields[2].Value, out residents)
                || string.IsNullOrWhiteSpace(fields[0].Value) || string.IsNullOrWhiteSpace(fields[3].Value))
            {
                MessageBox.Show("Проверьте формат полей.", "Ошибка ввода", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string owner = fields[3].Value.Trim();
            string tenants = string.IsNullOrWhiteSpace(fields[4].Value) ? owner : fields[4].Value.Trim();
            DataService.Execute(@"INSERT INTO dbo.Apartments_KURS (Number, Area, Residents, Owner, Tenants)
                VALUES (@number, @area, @residents, @owner, @tenants)",
                DataService.P("@number", fields[0].Value.Trim()),
                DataService.P("@area", area),
                DataService.P("@residents", residents),
                DataService.P("@owner", owner),
                DataService.P("@tenants", tenants));
            LoadData();
        }

        private void EditApartment_Click(object sender, RoutedEventArgs e)
        {
            DataRowView row = SelectedRow(DgApartments);
            if (row == null) { CheckSelection(DgApartments); return; }

            string currentTenants = row["Tenants"].ToString();
            var fields = new List<EditField>
            {
                new EditField { Label = "Номер квартиры", Value = row["Number"].ToString() },
                new EditField { Label = "Площадь, м²", Value = FormatDecimal(Convert.ToDecimal(row["Area"]), "N2") },
                new EditField { Label = "Количество жильцов", Value = row["Residents"].ToString() },
                new EditField { Label = "Собственник", Value = row["Owner"].ToString() },
                new EditField { Label = "Жильцы (через запятую)", Value = currentTenants }
            };
            if (!Ask(fields, "ИЗМЕНЕНИЕ КВАРТИРЫ", "Измените значения и сохраните запись."))
                return;

            decimal area;
            int residents;
            if (!TryDecimal(fields[1].Value, out area) || !int.TryParse(fields[2].Value, out residents))
            {
                MessageBox.Show("Проверьте формат площади и количества жильцов.", "Ошибка ввода",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string owner = fields[3].Value.Trim();
            string tenants = string.IsNullOrWhiteSpace(fields[4].Value) ? owner : fields[4].Value.Trim();
            DataService.Execute(@"UPDATE dbo.Apartments_KURS
                SET Number=@number, Area=@area, Residents=@residents, Owner=@owner, Tenants=@tenants
                WHERE Id=@id",
                DataService.P("@number", fields[0].Value.Trim()),
                DataService.P("@area", area),
                DataService.P("@residents", residents),
                DataService.P("@owner", owner),
                DataService.P("@tenants", tenants),
                DataService.P("@id", row["Id"]));
            LoadData();
        }

        private void DeleteApartment_Click(object sender, RoutedEventArgs e)
        {
            object id = SelectedId(DgApartments);
            if (id == null) { CheckSelection(DgApartments); return; }
            if (MessageBox.Show("Удалить квартиру и все связанные счётчики и показания?", "Удаление",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            DataService.Execute(@"DELETE FROM dbo.Readings_KURS
                WHERE MeterId IN (SELECT Id FROM dbo.Meters_KURS WHERE ApartmentId=@id);
                DELETE FROM dbo.Meters_KURS WHERE ApartmentId=@id;
                DELETE FROM dbo.Apartments_KURS WHERE Id=@id", DataService.P("@id", id));
            LoadData();
        }

        private void AddMeter_Click(object sender, RoutedEventArgs e)
        {
            var fields = new List<EditField>
            {
                new EditField { Label = "Квартира", Value = _apartments.Rows[0]["Number"].ToString() },
                new EditField { Label = "Ресурс", Value = _resources.Rows[0]["Name"].ToString() },
                new EditField { Label = "Серийный номер", Value = "" },
                new EditField { Label = "Дата установки", Value = "2026-09-01" }
            };
            if (!Ask(fields, "НОВЫЙ СЧЁТЧИК", "Квартира и ресурс должны существовать в справочниках."))
                return;

            DateTime date;
            if (string.IsNullOrWhiteSpace(fields[2].Value) || !TryDate(fields[3].Value, out date))
            {
                MessageBox.Show("Проверьте серийный номер и дату установки.", "Ошибка ввода",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            object apartmentId = FindId("SELECT Id FROM dbo.Apartments_KURS WHERE Number=@value", fields[0].Value.Trim());
            object resourceId = FindId("SELECT Id FROM dbo.Resources_KURS WHERE Name=@value", fields[1].Value.Trim());
            if (apartmentId == null || resourceId == null)
            {
                MessageBox.Show("Квартира или ресурс не найдены.", "Ошибка ввода", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            DataService.Execute(@"INSERT INTO dbo.Meters_KURS (ApartmentId, ResourceId, SerialNumber, InstallDate)
                VALUES (@apartment, @resource, @serial, @date)",
                DataService.P("@apartment", apartmentId),
                DataService.P("@resource", resourceId),
                DataService.P("@serial", fields[2].Value.Trim()),
                DataService.P("@date", date.Date));
            LoadData();
        }

        private void EditMeter_Click(object sender, RoutedEventArgs e)
        {
            DataRowView row = SelectedRow(DgMeters);
            if (row == null) { CheckSelection(DgMeters); return; }

            var fields = new List<EditField>
            {
                new EditField { Label = "Квартира", Value = row["ApartmentNumber"].ToString() },
                new EditField { Label = "Ресурс", Value = row["ResourceName"].ToString() },
                new EditField { Label = "Серийный номер", Value = row["SerialNumber"].ToString() },
                new EditField { Label = "Дата установки", Value = Convert.ToDateTime(row["InstallDate"]).ToString("yyyy-MM-dd") }
            };
            if (!Ask(fields, "ИЗМЕНЕНИЕ СЧЁТЧИКА", "Измените данные счётчика и сохраните запись."))
                return;

            DateTime date;
            if (!TryDate(fields[3].Value, out date))
            {
                MessageBox.Show("Проверьте дату установки.", "Ошибка ввода", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            object apartmentId = FindId("SELECT Id FROM dbo.Apartments_KURS WHERE Number=@value", fields[0].Value.Trim());
            object resourceId = FindId("SELECT Id FROM dbo.Resources_KURS WHERE Name=@value", fields[1].Value.Trim());
            if (apartmentId == null || resourceId == null)
            {
                MessageBox.Show("Квартира или ресурс не найдены.", "Ошибка ввода", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            DataService.Execute(@"UPDATE dbo.Meters_KURS
                SET ApartmentId=@apartment, ResourceId=@resource, SerialNumber=@serial, InstallDate=@date
                WHERE Id=@id",
                DataService.P("@apartment", apartmentId),
                DataService.P("@resource", resourceId),
                DataService.P("@serial", fields[2].Value.Trim()),
                DataService.P("@date", date.Date),
                DataService.P("@id", row["Id"]));
            LoadData();
        }

        private void DeleteMeter_Click(object sender, RoutedEventArgs e)
        {
            object id = SelectedId(DgMeters);
            if (id == null) { CheckSelection(DgMeters); return; }
            if (MessageBox.Show("Удалить счётчик и все его показания?", "Удаление",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            DataService.Execute(@"DELETE FROM dbo.Readings_KURS WHERE MeterId=@id;
                DELETE FROM dbo.Meters_KURS WHERE Id=@id", DataService.P("@id", id));
            LoadData();
        }

        private void AddReading_Click(object sender, RoutedEventArgs e)
        {
            var fields = new List<EditField>
            {
                new EditField { Label = "Квартира", Value = "101" },
                new EditField { Label = "Ресурс", Value = "Электроэнергия" },
                new EditField { Label = "Дата показания", Value = "2026-11-01" },
                new EditField { Label = "Значение счётчика", Value = "0,000" }
            };
            if (!Ask(fields, "НОВОЕ ПОКАЗАНИЕ", "Дата в формате ГГГГ-ММ-ДД. Для одной даты можно хранить одно показание счётчика."))
                return;
            SaveReading(null, fields);
        }

        private void EditReading_Click(object sender, RoutedEventArgs e)
        {
            DataRowView row = SelectedRow(DgReadings);
            if (row == null) { CheckSelection(DgReadings); return; }

            var fields = new List<EditField>
            {
                new EditField { Label = "Квартира", Value = row["ApartmentNumber"].ToString() },
                new EditField { Label = "Ресурс", Value = row["ResourceName"].ToString() },
                new EditField { Label = "Дата показания", Value = Convert.ToDateTime(row["ReadingDate"]).ToString("yyyy-MM-dd") },
                new EditField { Label = "Значение счётчика", Value = FormatDecimal(Convert.ToDecimal(row["Value"]), "N3") }
            };
            if (!Ask(fields, "ИЗМЕНЕНИЕ ПОКАЗАНИЯ", "Измените дату или значение и сохраните запись."))
                return;
            SaveReading(row["Id"], fields);
        }

        private void SaveReading(object id, List<EditField> fields)
        {
            DateTime date;
            decimal value;
            if (!TryDate(fields[2].Value, out date) || !TryDecimal(fields[3].Value, out value) || value < 0)
            {
                MessageBox.Show("Проверьте дату и неотрицательное значение показания.", "Ошибка ввода",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            object meterId = FindMeter(fields[0].Value.Trim(), fields[1].Value.Trim());
            if (meterId == null)
            {
                MessageBox.Show("Для выбранной квартиры и ресурса счётчик не найден.", "Ошибка ввода",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                if (id == null)
                {
                    DataService.Execute(@"INSERT INTO dbo.Readings_KURS (MeterId, ReadingDate, Value)
                        VALUES (@meter, @date, @value)",
                        DataService.P("@meter", meterId),
                        DataService.P("@date", date.Date),
                        DataService.P("@value", value));
                }
                else
                {
                    DataService.Execute(@"UPDATE dbo.Readings_KURS
                        SET MeterId=@meter, ReadingDate=@date, Value=@value WHERE Id=@id",
                        DataService.P("@meter", meterId),
                        DataService.P("@date", date.Date),
                        DataService.P("@value", value),
                        DataService.P("@id", id));
                }
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                MessageBox.Show("Показание на эту дату уже существует.", "Конфликт данных",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            LoadData();
        }

        private void DeleteReading_Click(object sender, RoutedEventArgs e)
        {
            object id = SelectedId(DgReadings);
            if (id == null) { CheckSelection(DgReadings); return; }
            if (MessageBox.Show("Удалить выбранное показание?", "Удаление",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            DataService.Execute("DELETE FROM dbo.Readings_KURS WHERE Id=@id", DataService.P("@id", id));
            LoadData();
        }

        private void AddTariff_Click(object sender, RoutedEventArgs e)
        {
            var fields = new List<EditField>
            {
                new EditField { Label = "Ресурс", Value = _resources.Rows[0]["Name"].ToString() },
                new EditField { Label = "Цена, руб.", Value = "0,00" },
                new EditField { Label = "Дата действия", Value = "2026-09-01" }
            };
            if (!Ask(fields, "НОВЫЙ ТАРИФ", "Для ресурса и даты можно хранить только одну цену."))
                return;
            SaveTariff(null, fields);
        }

        private void EditTariff_Click(object sender, RoutedEventArgs e)
        {
            DataRowView row = SelectedRow(DgTariffs);
            if (row == null) { CheckSelection(DgTariffs); return; }

            var fields = new List<EditField>
            {
                new EditField { Label = "Ресурс", Value = row["ResourceName"].ToString() },
                new EditField { Label = "Цена, руб.", Value = FormatDecimal(Convert.ToDecimal(row["Price"]), "N2") },
                new EditField { Label = "Дата действия", Value = Convert.ToDateTime(row["EffectiveDate"]).ToString("yyyy-MM-dd") }
            };
            if (!Ask(fields, "ИЗМЕНЕНИЕ ТАРИФА", "Измените цену или дату действия и сохраните запись."))
                return;
            SaveTariff(row["Id"], fields);
        }

        private void SaveTariff(object id, List<EditField> fields)
        {
            DateTime date;
            decimal price;
            if (!TryDecimal(fields[1].Value, out price) || price <= 0 || !TryDate(fields[2].Value, out date))
            {
                MessageBox.Show("Цена должна быть положительной, дата в формате ГГГГ-ММ-ДД.", "Ошибка ввода",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            object resourceId = FindId("SELECT Id FROM dbo.Resources_KURS WHERE Name=@value", fields[0].Value.Trim());
            if (resourceId == null)
            {
                MessageBox.Show("Ресурс не найден.", "Ошибка ввода", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                if (id == null)
                {
                    DataService.Execute(@"INSERT INTO dbo.Tariffs_KURS (ResourceId, Price, EffectiveDate)
                        VALUES (@resource, @price, @date)",
                        DataService.P("@resource", resourceId),
                        DataService.P("@price", price),
                        DataService.P("@date", date.Date));
                }
                else
                {
                    DataService.Execute(@"UPDATE dbo.Tariffs_KURS
                        SET ResourceId=@resource, Price=@price, EffectiveDate=@date WHERE Id=@id",
                        DataService.P("@resource", resourceId),
                        DataService.P("@price", price),
                        DataService.P("@date", date.Date),
                        DataService.P("@id", id));
                }
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                MessageBox.Show("Тариф на эту дату уже существует.", "Конфликт данных",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            LoadData();
        }

        private void DeleteTariff_Click(object sender, RoutedEventArgs e)
        {
            object id = SelectedId(DgTariffs);
            if (id == null) { CheckSelection(DgTariffs); return; }
            if (MessageBox.Show("Удалить выбранный тариф?", "Удаление",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            DataService.Execute("DELETE FROM dbo.Tariffs_KURS WHERE Id=@id", DataService.P("@id", id));
            LoadData();
        }

        private UserAccount SelectedUser()
        {
            return DgUsers.SelectedItem as UserAccount;
        }

        private static bool TryActive(string text, out bool active)
        {
            active = false;
            string value = (text ?? string.Empty).Trim().ToLowerInvariant();
            if (value == "1" || value == "да" || value == "true" || value == "yes")
            {
                active = true;
                return true;
            }
            if (value == "0" || value == "нет" || value == "false" || value == "no")
                return true;
            return false;
        }

        private static string NormalizeRole(string role)
        {
            foreach (string name in AuthService.RoleNames)
                if (string.Equals(name, role, StringComparison.OrdinalIgnoreCase))
                    return name;
            return role ?? string.Empty;
        }

        private string DefaultApartmentNumber()
        {
            return _apartments != null && _apartments.Rows.Count > 0
                ? _apartments.Rows[0]["Number"].ToString()
                : string.Empty;
        }

        private void AddUser_Click(object sender, RoutedEventArgs e)
        {
            var fields = new List<EditField>
            {
                new EditField { Label = "Логин", Value = "" },
                new EditField { Label = "Пароль", Value = "" },
                new EditField { Label = "Роль", Value = AuthService.UserRole },
                new EditField { Label = "Активна (да/нет)", Value = "да" },
                new EditField { Label = "Квартира (номер)", Value = DefaultApartmentNumber() }
            };
            if (!Ask(fields, "НОВАЯ УЧЁТНАЯ ЗАПИСЬ",
                    "Роли: Администратор, Оператор, Пользователь. Для пользователя укажите квартиру."))
                return;

            bool active;
            if (!TryActive(fields[3].Value, out active))
            {
                MessageBox.Show("Поле «Активна» примите значение да или нет.", "Ошибка ввода",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            AuthResult result = AuthService.CreateUser(fields[0].Value.Trim(), fields[1].Value,
                NormalizeRole(fields[2].Value), active, fields[4].Value.Trim());
            if (!result.Success)
            {
                MessageBox.Show(result.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            LoadUsers();
        }

        private void EditUser_Click(object sender, RoutedEventArgs e)
        {
            UserAccount user = SelectedUser();
            if (user == null) { CheckSelection(DgUsers); return; }

            var fields = new List<EditField>
            {
                new EditField { Label = "Логин", Value = user.Login },
                new EditField { Label = "Новый пароль", Value = "" },
                new EditField { Label = "Роль", Value = user.Role },
                new EditField { Label = "Активна (да/нет)", Value = user.IsActive ? "да" : "нет" },
                new EditField { Label = "Квартира (номер)", Value = user.ApartmentNumber }
            };
            if (!Ask(fields, "ИЗМЕНЕНИЕ УЧЁТНОЙ ЗАПИСИ",
                    "Оставьте пароль пустым, чтобы сохранить текущий. Для пользователя укажите квартиру."))
                return;

            bool active;
            if (!TryActive(fields[3].Value, out active))
            {
                MessageBox.Show("Поле «Активна» примите значение да или нет.", "Ошибка ввода",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string newLogin = fields[0].Value.Trim();
            string role = NormalizeRole(fields[2].Value);
            if (user.Login == App.CurrentLogin
                && (newLogin != user.Login || role != user.Role || !active))
            {
                MessageBox.Show("Нельзя изменить логин, роль или отключить текущую учётную запись.",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            AuthResult result = AuthService.UpdateUser(user.Login, newLogin, role, active,
                fields[1].Value, fields[4].Value.Trim());
            if (!result.Success)
            {
                MessageBox.Show(result.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (user.Login == App.CurrentLogin)
                App.CurrentLogin = newLogin;
            LoadUsers();
        }

        private void AssignRole_Click(object sender, RoutedEventArgs e)
        {
            UserAccount user = SelectedUser();
            if (user == null) { CheckSelection(DgUsers); return; }

            var fields = new List<EditField>
            {
                new EditField { Label = "Роль", Value = user.Role },
                new EditField { Label = "Активна (да/нет)", Value = user.IsActive ? "да" : "нет" },
                new EditField { Label = "Квартира (номер)", Value = user.ApartmentNumber }
            };
            if (!Ask(fields, "НАЗНАЧЕНИЕ РОЛИ",
                    "Роли: Администратор, Оператор, Пользователь. Для пользователя укажите квартиру."))
                return;

            bool active;
            if (!TryActive(fields[1].Value, out active))
            {
                MessageBox.Show("Поле «Активна» примите значение да или нет.", "Ошибка ввода",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string role = NormalizeRole(fields[0].Value);
            if (user.Login == App.CurrentLogin && (role != user.Role || !active))
            {
                MessageBox.Show("Нельзя изменить роль или отключить текущую учётную запись.",
                    "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            AuthResult result = AuthService.UpdateUser(user.Login, user.Login, role, active,
                string.Empty, fields[2].Value.Trim());
            if (!result.Success)
            {
                MessageBox.Show(result.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            LoadUsers();
        }

        private void DeleteUser_Click(object sender, RoutedEventArgs e)
        {
            UserAccount user = SelectedUser();
            if (user == null) { CheckSelection(DgUsers); return; }
            if (user.Login == App.CurrentLogin)
            {
                MessageBox.Show("Нельзя удалить текущую учётную запись.", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (MessageBox.Show("Удалить учётную запись «" + user.Login + "»?", "Удаление",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            AuthResult result = AuthService.DeleteUser(user.Login);
            if (!result.Success)
            {
                MessageBox.Show(result.Message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            LoadUsers();
        }

        private void Logout_Click(object sender, RoutedEventArgs e)
        {
            App.RestartSession();
        }

        private static object FindId(string sql, string value)
        {
            return DataService.Scalar(sql, DataService.P("@value", value));
        }

        private static object FindMeter(string apartmentNumber, string resourceName)
        {
            return DataService.Scalar(@"SELECT TOP 1 m.Id
                FROM dbo.Meters_KURS m
                JOIN dbo.Apartments_KURS a ON a.Id = m.ApartmentId
                JOIN dbo.Resources_KURS r ON r.Id = m.ResourceId
                WHERE a.Number=@apartment AND r.Name=@resource",
                DataService.P("@apartment", apartmentNumber),
                DataService.P("@resource", resourceName));
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(CaptureScreens), DispatcherPriority.Loaded);
        }

        private void CaptureScreens()
        {
            Directory.CreateDirectory(_screenshotDir);
            string[] names = { "ui_monitoring.png", "ui_apartments.png", "ui_readings.png", "ui_tariffs.png", "ui_reports.png", "ui_users.png" };
            for (int i = 0; i < names.Length; i++)
            {
                MainTabs.SelectedIndex = i;
                HighlightNav(i);
                UpdateLayout();
                RenderElement(RootLayout, Path.Combine(_screenshotDir, names[i]));
            }

            var login = new LoginWindow();
            login.LoginBox.Text = "operator";
            login.PasswordInput.Password = "operator123";
            login.Show();
            login.UpdateLayout();
            RenderElement(login.LoginRoot, Path.Combine(_screenshotDir, "ui_login.png"));
            login.Close();

            var register = new RegisterWindow();
            register.LoginBox.Text = "newuser";
            register.PasswordInput.Password = "newpass123";
            register.ConfirmInput.Password = "newpass123";
            if (register.ApartmentCombo.Items.Count > 0)
                register.ApartmentCombo.SelectedIndex = 0;
            register.Show();
            register.UpdateLayout();
            RenderElement(register.RegisterRoot, Path.Combine(_screenshotDir, "ui_register.png"));
            register.Close();

            var editFields = new List<EditField>
            {
                new EditField { Label = "Квартира", Value = "101" },
                new EditField { Label = "Ресурс", Value = "Электроэнергия" },
                new EditField { Label = "Дата показания", Value = "2026-11-01" },
                new EditField { Label = "Значение счётчика", Value = "4531,000" }
            };
            var edit = new EditDialog("НОВОЕ ПОКАЗАНИЕ",
                "Дата в формате ГГГГ-ММ-ДД. Для одной даты можно хранить одно показание счётчика.", editFields);
            edit.Show();
            edit.UpdateLayout();
            RenderElement(edit.DialogRoot, Path.Combine(_screenshotDir, "ui_reading_edit.png"));
            edit.Close();

            Application.Current.Shutdown();
        }

        private static void RenderElement(FrameworkElement element, string path)
        {
            element.UpdateLayout();
            int width = Math.Max(1, (int)Math.Ceiling(element.ActualWidth));
            int height = Math.Max(1, (int)Math.Ceiling(element.ActualHeight));
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(element);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(path))
                encoder.Save(stream);
        }
    }
}
