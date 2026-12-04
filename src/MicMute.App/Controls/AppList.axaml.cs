using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using MicMute.App.ViewModels;
using MicMute.Core.Localization;
using RentADeveloper.ResXLocalization;
using System.Collections;
using System.Windows.Input;

namespace MicMute.App.Controls;

/// <summary>
/// App names as removable chips, plus an "Add app" picker that lists running apps right away and
/// accepts any typed process name.
/// </summary>
public partial class AppList : UserControl
{
    public static readonly StyledProperty<IEnumerable?> AppsProperty = AvaloniaProperty.Register<AppList, IEnumerable?>(nameof(Apps));

    public static readonly StyledProperty<IEnumerable?> SuggestionsProperty = AvaloniaProperty.Register<AppList, IEnumerable?>(nameof(Suggestions));

    public static readonly StyledProperty<ICommand?> AddCommandProperty = AvaloniaProperty.Register<AppList, ICommand?>(nameof(AddCommand));

    public static readonly StyledProperty<ICommand?> RemoveCommandProperty = AvaloniaProperty.Register<AppList, ICommand?>(nameof(RemoveCommand));

    public static readonly StyledProperty<ICommand?> RefreshCommandProperty = AvaloniaProperty.Register<AppList, ICommand?>(nameof(RefreshCommand));

    public AppList() => InitializeComponent();

    public IEnumerable? Apps { get => GetValue(AppsProperty); set => SetValue(AppsProperty, value); }

    public IEnumerable? Suggestions { get => GetValue(SuggestionsProperty); set => SetValue(SuggestionsProperty, value); }

    public ICommand? AddCommand { get => GetValue(AddCommandProperty); set => SetValue(AddCommandProperty, value); }

    public ICommand? RemoveCommand { get => GetValue(RemoveCommandProperty); set => SetValue(RemoveCommandProperty, value); }

    /// <summary>Re-reads <see cref="Suggestions"/>; run each time the picker opens.</summary>
    public ICommand? RefreshCommand { get => GetValue(RefreshCommandProperty); set => SetValue(RefreshCommandProperty, value); }

    private string Query => Search.Text?.Trim() ?? string.Empty;

    private void OnPickerOpening(object? sender, EventArgs e)
    {
        RefreshCommand?.Execute(null);
        Search.Text = string.Empty;
        Filter();
        // Focus once the flyout's popup is in the visual tree.
        Avalonia.Threading.Dispatcher.UIThread.Post(() => Search.Focus(), Avalonia.Threading.DispatcherPriority.Loaded);
    }

    private void OnSearchChanged(object? sender, TextChangedEventArgs e) => Filter();

    private void Filter()
    {
        var added = new HashSet<string>(Apps?.OfType<string>() ?? [], StringComparer.OrdinalIgnoreCase);
        var query = Query;
        var matches = (Suggestions?.OfType<AppOption>() ?? [])
            .Where(a => !added.Contains(a.Match))
            .Where(a => query.Length == 0
                || a.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)
                || a.Match.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
        Results.ItemsSource = matches;
        Results.IsVisible = matches.Count > 0;
        ListHeader.IsVisible = matches.Count > 0;
        Results.SelectedIndex = query.Length > 0 && matches.Count > 0 ? 0 : -1;

        var exact = matches.Any(a => a.Match.Equals(query, StringComparison.OrdinalIgnoreCase));
        AddTyped.IsVisible = query.Length > 0 && !exact && !added.Contains(query);
        AddTyped.Content = Localizer.Current.Get(StringsKeys.appList_addTyped, MessageArguments.FromValues(query));
        Hint.IsVisible = query.Length == 0;
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Avalonia.Input.Key.Down when Results.ItemCount > 0:
                Results.SelectedIndex = Math.Min(Results.SelectedIndex + 1, Results.ItemCount - 1);
                e.Handled = true;
                break;
            case Avalonia.Input.Key.Up when Results.ItemCount > 0:
                Results.SelectedIndex = Math.Max(Results.SelectedIndex - 1, 0);
                e.Handled = true;
                break;
            case Avalonia.Input.Key.Enter:
                if (Results.SelectedItem is AppOption option)
                {
                    Add(option);
                }
                else if (Query.Length > 0)
                {
                    Add(Query);
                }

                e.Handled = true;
                break;
        }
    }

    private void OnResultTapped(object? sender, TappedEventArgs e)
    {
        if (Results.SelectedItem is AppOption option)
        {
            Add(option);
        }
    }

    private void OnAddTyped(object? sender, RoutedEventArgs e) => Add(Query);

    private void Add(object app)
    {
        AddCommand?.Execute(app);
        AddButton.Flyout?.Hide();
    }
}