using System.Collections.Generic;
using System.Windows;

namespace Kursovaya_Kostrykin
{
    public class EditField
    {
        public string Label { get; set; }
        public string Value { get; set; }
    }

    public partial class EditDialog : Window
    {
        public List<EditField> Fields { get; private set; }

        public EditDialog(string title, string hint, List<EditField> fields)
        {
            InitializeComponent();
            TitleText.Text = title;
            HintText.Text = hint;
            Fields = fields;
            FieldsList.ItemsSource = Fields;
            DataContext = this;
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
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
