using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace Kursovaya_Kostrykin
{
    public partial class RegisterWindow : Window
    {
        private static readonly CultureInfo Ru = CultureInfo.GetCultureInfo("ru-RU");

        public RegisterWindow()
        {
            InitializeComponent();
            LoadApartments();
        }

        public string RegisteredLogin { get; private set; }

        private void LoadApartments()
        {
            try
            {
                DataTable table = AuthService.GetApartments();
                var items = new List<ComboItem>();
                foreach (DataRow row in table.Rows)
                {
                    string number = row["Number"].ToString();
                    string area = Convert.ToDecimal(row["Area"]).ToString("N2", Ru);
                    string residents = row["Residents"].ToString();
                    items.Add(new ComboItem
                    {
                        Key = number,
                        Value = number + " — " + area + " м², " + residents + " чел."
                    });
                }

                ApartmentCombo.ItemsSource = items;
                if (items.Count > 0)
                    ApartmentCombo.SelectedIndex = 0;
                else
                {
                    ErrorText.Text = "В базе данных нет квартир. Обратитесь к администратору.";
                    RegisterButton.IsEnabled = false;
                }
            }
            catch (Exception ex)
            {
                ErrorText.Text = "Не удалось загрузить список квартир: " + ex.Message;
                RegisterButton.IsEnabled = false;
            }
        }

        private void ApartmentCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            var item = ApartmentCombo.SelectedItem as ComboItem;
            if (item == null)
            {
                ApartmentInfoText.Text = "";
                return;
            }

            DataRow info = AuthService.GetApartmentInfo(item.Key);
            if (info == null)
            {
                ApartmentInfoText.Text = "Информация по квартире недоступна.";
                return;
            }

            string tenants = info["Tenants"].ToString();
            if (string.IsNullOrWhiteSpace(tenants))
                tenants = info["Owner"].ToString();

            string area = Convert.ToDecimal(info["Area"]).ToString("N2", Ru);
            ApartmentInfoText.Text = "Площадь: " + area + " м²; жильцов: " + info["Residents"]
                + "; жильцы: " + tenants;
        }

        private void Register_Click(object sender, RoutedEventArgs e)
        {
            string apartment = ApartmentCombo.SelectedValue == null
                ? string.Empty
                : ApartmentCombo.SelectedValue.ToString();

            AuthResult result = AuthService.Register(
                LoginBox.Text, PasswordInput.Password, ConfirmInput.Password, apartment);
            if (!result.Success)
            {
                ErrorText.Text = result.Message;
                return;
            }

            RegisteredLogin = LoginBox.Text.Trim();
            DialogResult = true;
            Close();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}
