using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using PWPartyScanner.Models;
using PWPartyScanner.Services;

namespace PWPartyScanner;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<ScanResult> _results = new();
    private string[] _selectedFiles = Array.Empty<string>();
    private PlayerEntry[] _combinedPlayers = Array.Empty<PlayerEntry>();

    public MainWindow()
    {
        InitializeComponent();
        ResultsList.ItemsSource = _results;
    }

    private void SelectButton_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "Оберіть скріншоти Perfect World",
            Filter = "Зображення|*.png;*.jpg;*.jpeg;*.bmp;*.webp|Усі файли|*.*",
            Multiselect = true
        };

        if (dlg.ShowDialog(this) != true) return;

        _selectedFiles = dlg.FileNames;
        _results.Clear();
        _combinedPlayers = Array.Empty<PlayerEntry>();
        CombinedPlayersList.ItemsSource = null;
        CombinedCountRun.Text = "0";
        CombinedExpander.Visibility = Visibility.Collapsed;

        ProcessButton.IsEnabled = _selectedFiles.Length > 0;
        ExportButton.IsEnabled = false;
        StatusText.Text = $"Обрано файлів: {_selectedFiles.Length}.";
    }

    private async void ProcessButton_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedFiles.Length == 0) return;

        SelectButton.IsEnabled = false;
        ProcessButton.IsEnabled = false;
        ExportButton.IsEnabled = false;
        _results.Clear();
        CombinedExpander.Visibility = Visibility.Collapsed;

        try
        {
            for (var i = 0; i < _selectedFiles.Length; i++)
            {
                var file = _selectedFiles[i];
                StatusText.Text = $"Опрацювання {i + 1}/{_selectedFiles.Length}: {Path.GetFileName(file)}";

                ScanResult result;
                try
                {
                    // Tesseract/OpenCV are native libraries. Create, use and dispose the OCR
                    // service on the SAME worker thread. Creating TesseractEngine on the UI
                    // thread and then using it inside Task.Run can cause a native process crash
                    // that bypasses normal C# exception handling.
                    result = await Task.Run(() =>
                    {
                        using var ocr = new OcrService(AppContext.BaseDirectory);
                        return ocr.Scan(file);
                    });
                }
                catch (Exception ex)
                {
                    App.WriteCrashLog(ex, $"Processing {file}");
                    result = new ScanResult
                    {
                        FileName = Path.GetFileName(file),
                        FilePath = file,
                        Status = "Помилка: " + ex.Message
                    };
                }

                _results.Add(result);
            }

            UpdateCombinedResult();
            ExportButton.IsEnabled = _results.Any(r => r.UniqueCount > 0);

            var mergeInfo = MergeScreenshotsCheckBox.IsChecked == true && _results.Count >= 2
                ? $" Разом унікальних по всіх: {_combinedPlayers.Length}."
                : string.Empty;

            StatusText.Text = $"Готово. Опрацьовано {_results.Count} файлів.{mergeInfo}";
        }
        catch (Exception ex)
        {
            App.WriteCrashLog(ex, "ProcessButton_Click");
            MessageBox.Show(this,
                ex.Message + "\n\nДеталі записано у PWPartyScanner_error.log поруч із програмою.",
                "Помилка",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            StatusText.Text = "Помилка ініціалізації OCR.";
        }
        finally
        {
            SelectButton.IsEnabled = true;
            ProcessButton.IsEnabled = _selectedFiles.Length > 0;
        }
    }

    private void MergeScreenshotsCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded) return;
        UpdateCombinedResult();
    }

    private void UpdateCombinedResult()
    {
        var shouldMerge = MergeScreenshotsCheckBox.IsChecked == true && _results.Count >= 2;

        if (!shouldMerge)
        {
            _combinedPlayers = Array.Empty<PlayerEntry>();
            CombinedPlayersList.ItemsSource = null;
            CombinedCountRun.Text = "0";
            CombinedExpander.Visibility = Visibility.Collapsed;
            return;
        }

        _combinedPlayers = _results
            .SelectMany(r => r.UniquePlayers)
            .DistinctBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();

        CombinedPlayersList.ItemsSource = _combinedPlayers;
        CombinedCountRun.Text = _combinedPlayers.Length.ToString();
        CombinedExpander.Visibility = Visibility.Visible;
        CombinedExpander.IsExpanded = true;
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            Title = "Зберегти результат",
            Filter = "Text file|*.txt",
            FileName = "players_report.txt"
        };

        if (dlg.ShowDialog(this) != true) return;

        var sb = new StringBuilder();
        foreach (var item in _results)
        {
            sb.AppendLine($"Файл: {item.FileName}");
            sb.AppendLine($"Гравці поряд — рядків на скріні: {item.NearbyDetectedCount}");
            sb.AppendLine($"Гравці поряд — зі списку: {item.NearbyPlayers.Count(x => x.IsKnown)}");
            foreach (var player in item.NearbyPlayers.Where(x => x.IsKnown)) sb.AppendLine(player.Name);

            sb.AppendLine($"Члени групи — рядків на скріні: {item.PartyDetectedCount}");
            sb.AppendLine($"Члени групи — зі списку: {item.PartyPlayers.Count(x => x.IsKnown)}");
            foreach (var player in item.PartyPlayers.Where(x => x.IsKnown)) sb.AppendLine(player.Name);

            sb.AppendLine($"Унікальних: {item.UniqueCount}");
            foreach (var player in item.UniquePlayers) sb.AppendLine(player.Name);
            sb.AppendLine();
        }

        if (MergeScreenshotsCheckBox.IsChecked == true && _results.Count >= 2)
        {
            UpdateCombinedResult();
            sb.AppendLine("========================================");
            sb.AppendLine("РАЗОМ ПО ВСІХ СКРІНШОТАХ");
            sb.AppendLine($"Унікальних: {_combinedPlayers.Length}");
            foreach (var player in _combinedPlayers) sb.AppendLine(player.Name);
            sb.AppendLine();
        }

        File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
        StatusText.Text = $"Збережено: {dlg.FileName}";
    }

    private static string PlayersFile => Path.Combine(AppContext.BaseDirectory, "players_list.txt");

    private void PlayersListButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var names = new ObservableCollection<string>(ReadPlayerNames());

            var panel = new DockPanel { Margin = new Thickness(12) };
            var heading = new TextBlock
            {
                Text = $"Гравці у players_list.txt: {names.Count}",
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            };
            DockPanel.SetDock(heading, Dock.Top);
            panel.Children.Add(heading);
            var list = new ListBox { ItemsSource = names };
            panel.Children.Add(list);

            var window = new Window
            {
                Owner = this,
                Title = "Players list",
                Width = 380,
                Height = 550,
                MinWidth = 300,
                MinHeight = 300,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Content = panel
            };

            var edit = new MenuItem { Header = "Редагувати" };
            var delete = new MenuItem { Header = "Видалити" };
            var menu = new ContextMenu();
            menu.Items.Add(edit);
            menu.Items.Add(delete);
            list.ContextMenu = menu;

            list.PreviewMouseRightButtonDown += (_, args) =>
            {
                var source = args.OriginalSource as DependencyObject;
                var item = source is null ? null : ItemsControl.ContainerFromElement(list, source) as ListBoxItem;
                list.SelectedItem = item?.DataContext;
            };
            menu.Opened += (_, _) => edit.IsEnabled = delete.IsEnabled = list.SelectedItem is string;

            void RefreshNames(string? selected = null)
            {
                names.Clear();
                foreach (var name in ReadPlayerNames()) names.Add(name);
                heading.Text = $"Гравці у players_list.txt: {names.Count}";
                list.SelectedItem = selected;
            }

            edit.Click += (_, _) =>
            {
                if (list.SelectedItem is not string oldName) return;
                var newName = ShowEditNameDialog(window, oldName, names);
                if (newName is null || newName == oldName) return;

                try
                {
                    UpdatePlayerFile(oldName, newName);
                    foreach (var entry in AllScannedPlayers().Where(x => x.Name.Equals(oldName, StringComparison.OrdinalIgnoreCase)))
                        entry.Name = newName;
                    RefreshKnownResults();
                    RefreshNames(newName);
                    StatusText.Text = $"Змінено ім'я: {oldName} → {newName}";
                }
                catch (Exception ex)
                {
                    MessageBox.Show(window, ex.Message, "Не вдалося змінити ім'я", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };

            delete.Click += (_, _) =>
            {
                if (list.SelectedItem is not string oldName) return;
                if (MessageBox.Show(window, $"Видалити «{oldName}» зі списку?", "Видалити гравця",
                        MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;

                try
                {
                    UpdatePlayerFile(oldName, null);
                    foreach (var entry in AllScannedPlayers().Where(x => x.Name.Equals(oldName, StringComparison.OrdinalIgnoreCase)))
                        entry.IsKnown = false;
                    RefreshKnownResults();
                    RefreshNames();
                    StatusText.Text = $"Видалено зі списку: {oldName}";
                }
                catch (Exception ex)
                {
                    MessageBox.Show(window, ex.Message, "Не вдалося видалити гравця", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };

            window.ShowDialog();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Не вдалося відкрити список гравців", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static string[] ReadPlayerNames() => File.ReadAllLines(PlayersFile, Encoding.UTF8)
        .Select(x => x.Trim())
        .Where(x => x.Length > 0)
        .ToArray();

    private static void UpdatePlayerFile(string oldName, string? newName)
    {
        var names = ReadPlayerNames().ToList();
        var index = names.FindIndex(x => x.Equals(oldName, StringComparison.OrdinalIgnoreCase));
        if (index < 0) throw new InvalidOperationException($"Ім'я «{oldName}» вже відсутнє у списку.");
        if (newName is not null && names.Where((_, i) => i != index)
                .Any(x => x.Equals(newName, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Ім'я «{newName}» вже є у списку.");

        if (newName is null) names.RemoveAt(index);
        else names[index] = newName;
        File.WriteAllLines(PlayersFile, names, new UTF8Encoding(false));
    }

    private static string? ShowEditNameDialog(Window owner, string current, IEnumerable<string> names)
    {
        var input = new TextBox { Text = current, Margin = new Thickness(0, 5, 0, 10) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var save = new Button { Content = "Зберегти", Width = 85, IsDefault = true, Margin = new Thickness(0, 0, 6, 0) };
        var cancel = new Button { Content = "Скасувати", Width = 85, IsCancel = true };
        buttons.Children.Add(save);
        buttons.Children.Add(cancel);

        var panel = new StackPanel { Margin = new Thickness(12) };
        panel.Children.Add(new TextBlock { Text = "Ім'я гравця:" });
        panel.Children.Add(input);
        panel.Children.Add(buttons);

        var dialog = new Window
        {
            Owner = owner,
            Title = "Редагувати гравця",
            Width = 340,
            Height = 150,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = panel
        };
        dialog.Loaded += (_, _) => { input.Focus(); input.SelectAll(); };
        save.Click += (_, _) =>
        {
            var value = input.Text.Trim();
            if (value.Length == 0 || value.Contains('\r') || value.Contains('\n'))
            {
                MessageBox.Show(dialog, "Введіть ім'я в одному рядку.", "Некоректне ім'я", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (names.Any(x => !x.Equals(current, StringComparison.OrdinalIgnoreCase) &&
                               x.Equals(value, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(dialog, "Таке ім'я вже є у списку.", "Некоректне ім'я", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            dialog.DialogResult = true;
        };
        return dialog.ShowDialog() == true ? input.Text.Trim() : null;
    }

    private IEnumerable<PlayerEntry> AllScannedPlayers() => _results
        .SelectMany(r => r.NearbyPlayers.Concat(r.PartyPlayers).Concat(r.UniquePlayers));

    private void RefreshKnownResults()
    {
        foreach (var result in _results) result.RebuildUniquePlayers();
        UpdateCombinedResult();
        ExportButton.IsEnabled = _results.Any(r => r.UniqueCount > 0);
    }

    private void AddPlayer_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: PlayerEntry player } || player.IsKnown) return;

        try
        {
            var contents = File.ReadAllText(PlayersFile, Encoding.UTF8);
            var names = contents.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (!names.Any(x => x.Trim().Equals(player.Name, StringComparison.OrdinalIgnoreCase)))
            {
                var separator = contents.Length > 0 && !contents.EndsWith('\n') ? Environment.NewLine : string.Empty;
                File.AppendAllText(PlayersFile, separator + player.Name + Environment.NewLine, new UTF8Encoding(false));
            }

            foreach (var entry in AllScannedPlayers())
            {
                if (entry.Name.Equals(player.Name, StringComparison.OrdinalIgnoreCase)) entry.IsKnown = true;
            }
            RefreshKnownResults();
            StatusText.Text = $"Додано до players_list.txt: {player.Name}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Не вдалося додати гравця", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
