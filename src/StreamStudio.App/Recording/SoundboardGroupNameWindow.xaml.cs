using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Interop;
using Microsoft.Extensions.Logging;
using StreamStudio.App.Shell;
using StreamStudio.Core.Studio;

namespace StreamStudio.App.Recording;

/// <summary>The small naming dialog used by the sound recorder and the pop-out soundboard.</summary>
internal sealed partial class SoundboardGroupNameWindow : Window
{
    private readonly Func<string, string?> _validate;
    private readonly Func<string, string?> _submit;
    private readonly ILogger _logger;
    private bool _touched;
    private string? _failure;

    public SoundboardGroupNameWindow(Window? owner, string? parentName, Func<string, string?> validate, Func<string, string?> submit, ILogger logger)
    {
        _validate = validate;
        _submit = submit;
        _logger = logger;
        InitializeComponent();
        if (owner is not null) Owner = owner;
        WindowStartupLocation = owner is null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        Title = parentName is null ? "New group" : "New subgroup";
        TitleText.Text = Title;
        if (parentName is not null)
        {
            IntroText.Text = $"In {parentName}";
            IntroText.Visibility = Visibility.Visible;
        }

        NameBox.MaxLength = SoundboardGroups.MaxNameLength;
        AutomationProperties.SetName(NameBox, "Group name");
        NameBox.TextChanged += (_, _) =>
        {
            _touched = true;
            _failure = null;
            Check();
        };
        Loaded += (_, _) =>
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle != nint.Zero) User32.KeepOutOfCaptures(handle);
            NameBox.Focus();
        };
        Check();
    }

    private void Check()
    {
        var problem = _validate(NameBox.Text);
        CreateButton.IsEnabled = problem is null;
        var shown = _failure ?? (_touched ? problem : null);
        ProblemText.Text = shown ?? string.Empty;
        ProblemText.Visibility = shown is null ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetHelpText(NameBox, shown ?? string.Empty);
    }

    private void OnCreateClick(object sender, RoutedEventArgs e)
    {
        _touched = true;
        _failure = _validate(NameBox.Text);
        if (_failure is not null) { Check(); return; }
        try
        {
            _failure = _submit(NameBox.Text.Trim());
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Couldn't create a soundboard group");
            _failure = "Couldn't create the group. Try again.";
        }

        if (_failure is null) DialogResult = true;
        else Check();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled) return;
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            DialogResult = false;
        }
        else if (e.Key == Key.Enter && NameBox.IsFocused && CreateButton.IsEnabled)
        {
            e.Handled = true;
            OnCreateClick(this, new RoutedEventArgs());
        }
    }
}
