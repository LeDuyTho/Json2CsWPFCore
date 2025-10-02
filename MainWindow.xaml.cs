using System.Windows;

namespace Json2CsWPFCore
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            txtInput.TextArea.TextView.Margin = new Thickness(10, 0, 0, 0);
            txtOutput.TextArea.TextView.Margin = new Thickness(10, 0, 0, 0);
        }

        private void Convert_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                txtOutput.Clear();

                string json = txtInput.Text;
                if (string.IsNullOrWhiteSpace(json))
                {
                    txtOutput.Text = "// Please enter JSON input.";
                    return;
                }

                var root = JsonClassBuilderWithQueue.BuildTree(json, "Root");

                string classCode = ClassGenerator.GenerateClass(root);
                txtOutput.Text = classCode;

                Clipboard.SetText(classCode);
            }
            catch (Exception ex)
            {
                txtOutput.Text = "// Error: " + ex.Message;
            }
        }
    }
}