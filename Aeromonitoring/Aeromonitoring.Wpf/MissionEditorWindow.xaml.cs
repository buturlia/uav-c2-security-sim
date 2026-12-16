using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;

namespace Aeromonitoring.Wpf;

public partial class MissionEditorWindow : Window
{
    private static string? lastDirectory;
    private readonly MissionEditorViewModel viewModel;

    public MissionEditorWindow(MissionEditorViewModel viewModel)
    {
        InitializeComponent();

        this.viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        DataContext = viewModel;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (viewModel.TrySave())
            DialogResult = true;
    }

    private void PointRow_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is ListBoxItem item)
            item.IsSelected = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    private void Import_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Импорт полётного задания",
            Filter = "JSON-файлы задания (*.json)|*.json|Все файлы (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };

        if (!string.IsNullOrEmpty(lastDirectory) && Directory.Exists(lastDirectory))
            dialog.InitialDirectory = lastDirectory;

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            string json = File.ReadAllText(dialog.FileName, Encoding.UTF8);

            if (viewModel.LoadFromJson(json))
                lastDirectory = Path.GetDirectoryName(dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            viewModel.ReportError($"Не удалось прочитать файл: {ex.Message}");
        }
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (!viewModel.TryPrepareExport(out string json, out string suggestedFileName))
            return;

        var dialog = new SaveFileDialog
        {
            Title = "Экспорт полётного задания",
            Filter = "JSON-файлы задания (*.json)|*.json|Все файлы (*.*)|*.*",
            DefaultExt = ".json",
            AddExtension = true,
            FileName = suggestedFileName,
            OverwritePrompt = true
        };

        if (!string.IsNullOrEmpty(lastDirectory) && Directory.Exists(lastDirectory))
            dialog.InitialDirectory = lastDirectory;

        if (dialog.ShowDialog(this) != true)
            return;

        try
        {
            File.WriteAllText(dialog.FileName, json, new UTF8Encoding(false));
            lastDirectory = Path.GetDirectoryName(dialog.FileName);
            viewModel.ReportExported(dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            viewModel.ReportError($"Не удалось сохранить файл: {ex.Message}");
        }
    }
}
