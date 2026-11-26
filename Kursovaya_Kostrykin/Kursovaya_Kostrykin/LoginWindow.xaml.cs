using System.Windows;
using System.Windows.Input;

namespace Kursovaya_Kostrykin
{
    public partial class LoginWindow : Window
    {
        public LoginWindow()
        {
            InitializeComponent();
        }

        private void Login_Click(object sender, RoutedEventArgs e)
        {
            AuthResult result = AuthService.Authenticate(LoginBox.Text, PasswordInput.Password);
            if (!result.Success)
            {
                ErrorText.Text = result.Message;
                ErrorText.Foreground = (System.Windows.Media.Brush)FindResource("ErrorBrush");
                PasswordInput.Clear();
                PasswordInput.Focus();
                return;
            }

            App.CurrentRole = result.Role;
            App.CurrentLogin = LoginBox.Text.Trim();
            App.CurrentApartmentNumber = result.ApartmentNumber ?? "";
            DialogResult = true;
            Close();
        }

        private void Register_Click(object sender, RoutedEventArgs e)
        {
            var register = new RegisterWindow();
            if (register.ShowDialog() != true || string.IsNullOrEmpty(register.RegisteredLogin))
                return;

            LoginBox.Text = register.RegisteredLogin;
            ErrorText.Text = "Учётная запись создана. Введите пароль и нажмите «Войти».";
            ErrorText.Foreground = (System.Windows.Media.Brush)FindResource("SuccessBrush");
            PasswordInput.Clear();
            PasswordInput.Focus();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void LoginBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                Login_Click(sender, e);
        }

        private void PasswordInput_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
                Login_Click(sender, e);
        }
    }
}
