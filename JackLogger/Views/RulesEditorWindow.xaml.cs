using System.IO;
using System.Windows;
using System.Windows.Media;
using JackLogger.Monitoring.Alerting;

namespace JackLogger.Views;

/// <summary>In-app editor for <c>rules.yaml</c>.
/// Validates the YAML with <see cref="RuleParser"/> before saving,
/// then triggers a live reload of the monitoring engine.</summary>
public partial class RulesEditorWindow : Window
{
    private readonly string _rulesPath;

    public RulesEditorWindow()
    {
        InitializeComponent();

        // Ensure the file (and guide) exist before we try to read it
        App.MonitoringService.EnsureFiles();
        _rulesPath = App.MonitoringService.RulesFilePath;

        try
        {
            YamlEditor.Text = File.ReadAllText(_rulesPath);
        }
        catch (Exception ex)
        {
            YamlEditor.Text = $"# Could not load {_rulesPath}\n# {ex.Message}\n";
        }
    }

    // ── Button handlers ───────────────────────────────────────────────────────

    private void ValidateButton_Click(object sender, RoutedEventArgs e) => Validate();

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        if (!Validate()) return;

        try
        {
            File.WriteAllText(_rulesPath, YamlEditor.Text);
            App.MonitoringService.ReloadRules();
            SetStatus("✓ Saved and applied — monitoring engine reloaded.", success: true);
        }
        catch (Exception ex)
        {
            SetStatus($"✗ Save failed: {ex.Message}", success: false);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e) => Close();

    // ── Helpers ───────────────────────────────────────────────────────────────

    private bool Validate()
    {
        try
        {
            var rules = RuleParser.ParseYaml(YamlEditor.Text);
            SetStatus($"✓ Valid — {rules.Count} rule(s) parsed successfully.", success: true);
            return true;
        }
        catch (Exception ex)
        {
            SetStatus($"✗ Parse error: {ex.Message}", success: false);
            return false;
        }
    }

    private void SetStatus(string text, bool success)
    {
        ValidationStatus.Text       = text;
        ValidationStatus.Foreground = success
            ? new SolidColorBrush(Color.FromRgb(0x43, 0xA0, 0x47))  // green
            : new SolidColorBrush(Color.FromRgb(0xE5, 0x39, 0x35));  // red
    }
}
