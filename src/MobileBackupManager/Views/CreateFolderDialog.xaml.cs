using System.Windows;

namespace MobileBackupManager.Views;

public partial class CreateFolderDialog : Window
{
    public CreateFolderDialog()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            FolderNameInput.Focus();
        };
    }

    public string FolderName => FolderNameInput.Text;

    private void CreateButton_OnClick(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(FolderNameInput.Text))
        {
            ValidationMessage.Text = "Enter a folder name to continue.";
            FolderNameInput.Focus();
            return;
        }

        DialogResult = true;
    }
}
