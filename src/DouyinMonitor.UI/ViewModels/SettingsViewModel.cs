using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using DouyinMonitor.ConfigService;
using DouyinMonitor.LogService;

namespace DouyinMonitor.UI.ViewModels;

public class SettingsViewModel : INotifyPropertyChanged
{
    private readonly IConfigManager _configManager;
    private readonly ILogManager _logManager;
    private string _statusMessage = string.Empty;
    private string _statusColor = "Green";

    public SettingsViewModel(IConfigManager configManager, ILogManager logManager)
    {
        _configManager = configManager;
        _logManager = logManager;

        SaveCommand = new RelayCommand(Save);
        ResetCommand = new RelayCommand(Reset);
        BrowseTemplateFolderCommand = new RelayCommand(BrowseTemplateFolder);
    }

    // Expose config sections
    public AppConfig Config => _configManager.Config;
    public ApplicationConfig Application => Config.Application;
    public CaptureConfig Capture => Config.Capture;
    public RecognitionConfig Recognition => Config.Recognition;
    public AlertConfig Alert => Config.Alert;

    // ---- Push: Server酱 ----

    public string ServerChanSendKey
    {
        get => GetServerChanChannel()?.SendKey ?? string.Empty;
        set
        {
            var ch = GetOrCreateServerChanChannel();
            ch.SendKey = value;
            OnPropertyChanged();
        }
    }

    public bool ServerChanEnabled
    {
        get => GetServerChanChannel()?.Enabled ?? false;
        set
        {
            var ch = GetOrCreateServerChanChannel();
            ch.Enabled = value;
            OnPropertyChanged();
        }
    }

    // ---- Push: 阿里云电话通知 (TTS) ----

    public string AliyunAccessKeyId
    {
        get => GetAliyunChannel()?.AccessKeyId ?? string.Empty;
        set
        {
            var ch = GetOrCreateAliyunChannel();
            ch.AccessKeyId = value;
            OnPropertyChanged();
        }
    }

    public string AliyunAccessKeySecret
    {
        get => GetAliyunChannel()?.AccessKeySecret ?? string.Empty;
        set
        {
            var ch = GetOrCreateAliyunChannel();
            ch.AccessKeySecret = value;
            OnPropertyChanged();
        }
    }

    public string AliyunCalledShowNumber
    {
        get => GetAliyunChannel()?.CalledShowNumber ?? string.Empty;
        set
        {
            var ch = GetOrCreateAliyunChannel();
            ch.CalledShowNumber = value;
            OnPropertyChanged();
        }
    }

    public string AliyunCalledNumber
    {
        get => GetAliyunChannel()?.CalledNumber ?? string.Empty;
        set
        {
            var ch = GetOrCreateAliyunChannel();
            ch.CalledNumber = value;
            OnPropertyChanged();
        }
    }

    public string AliyunTtsCode
    {
        get => GetAliyunChannel()?.TtsCode ?? string.Empty;
        set
        {
            var ch = GetOrCreateAliyunChannel();
            ch.TtsCode = value;
            OnPropertyChanged();
        }
    }

    public string AliyunTtsParam
    {
        get => GetAliyunChannel()?.TtsParam ?? string.Empty;
        set
        {
            var ch = GetOrCreateAliyunChannel();
            ch.TtsParam = string.IsNullOrWhiteSpace(value) ? null : value;
            OnPropertyChanged();
        }
    }

    public bool AliyunEnabled
    {
        get => GetAliyunChannel()?.Enabled ?? false;
        set
        {
            var ch = GetOrCreateAliyunChannel();
            ch.Enabled = value;
            OnPropertyChanged();
        }
    }

    // ---- 模板文件夹 ----

    public string TemplateDirectory
    {
        get => Recognition.TemplateDirectory;
        set
        {
            Recognition.TemplateDirectory = value;
            OnPropertyChanged();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set { _statusMessage = value; OnPropertyChanged(); }
    }

    public string StatusColor
    {
        get => _statusColor;
        set { _statusColor = value; OnPropertyChanged(); }
    }

    public ICommand SaveCommand { get; }
    public ICommand ResetCommand { get; }
    // ---- 微信自动拨号 ----

    public bool WeChatAutomationEnabled
    {
        get => Config.WeChatAutomation.Enabled;
        set
        {
            Config.WeChatAutomation.Enabled = value;
            OnPropertyChanged();
        }
    }

    public string WeChatContactName
    {
        get => Config.WeChatAutomation.ContactName;
        set
        {
            Config.WeChatAutomation.ContactName = value;
            OnPropertyChanged();
        }
    }

    public string WeChatCallType
    {
        get => Config.WeChatAutomation.CallType;
        set
        {
            Config.WeChatAutomation.CallType = value;
            OnPropertyChanged();
        }
    }

    public int WeChatActivateDelayMs
    {
        get => Config.WeChatAutomation.ActivateDelayMs;
        set
        {
            Config.WeChatAutomation.ActivateDelayMs = value;
            OnPropertyChanged();
        }
    }

    public int WeChatKeyPressDelayMs
    {
        get => Config.WeChatAutomation.KeyPressDelayMs;
        set
        {
            Config.WeChatAutomation.KeyPressDelayMs = value;
            OnPropertyChanged();
        }
    }

    public ICommand BrowseTemplateFolderCommand { get; }

    private void BrowseTemplateFolder()
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "选择模板图片文件夹",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
            InitialDirectory = Directory.Exists(TemplateDirectory)
                ? TemplateDirectory
                : AppDomain.CurrentDomain.BaseDirectory
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            TemplateDirectory = dialog.SelectedPath;
        }
    }

    private async void Save()
    {
        try
        {
            var errors = _configManager.Validate(Config);
            if (errors.Count > 0)
            {
                StatusMessage = $"❌ 配置验证失败: {string.Join("; ", errors)}";
                StatusColor = "Red";
                return;
            }

            await _configManager.SaveAsync();
            StatusMessage = "✅ 配置已保存";
            StatusColor = "Green";
        }
        catch (Exception ex)
        {
            StatusMessage = $"❌ 保存失败: {ex.Message}";
            StatusColor = "Red";
        }
    }

    private async void Reset()
    {
        var defaults = _configManager.GetDefault();
        Config.Application = defaults.Application;
        Config.Capture = defaults.Capture;
        Config.Recognition = defaults.Recognition;
        Config.Alert = defaults.Alert;
        Config.Push = defaults.Push;
        Config.WatchDog = defaults.WatchDog;
        Config.Logging = defaults.Logging;
        Config.Windows = defaults.Windows;
        Config.WeChatAutomation = defaults.WeChatAutomation;
        Config.Version = defaults.Version;

        await _configManager.SaveAsync();
        StatusMessage = "🔄 已重置为默认配置";
        StatusColor = "Gray";

        // Notify all bindings
        OnPropertyChanged(nameof(Config));
        OnPropertyChanged(nameof(ServerChanSendKey));
        OnPropertyChanged(nameof(ServerChanEnabled));
        OnPropertyChanged(nameof(AliyunAccessKeyId));
        OnPropertyChanged(nameof(AliyunAccessKeySecret));
        OnPropertyChanged(nameof(AliyunCalledShowNumber));
        OnPropertyChanged(nameof(AliyunCalledNumber));
        OnPropertyChanged(nameof(AliyunTtsCode));
        OnPropertyChanged(nameof(AliyunTtsParam));
        OnPropertyChanged(nameof(AliyunEnabled));
        OnPropertyChanged(nameof(TemplateDirectory));
        OnPropertyChanged(nameof(WeChatAutomationEnabled));
        OnPropertyChanged(nameof(WeChatContactName));
        OnPropertyChanged(nameof(WeChatCallType));
        OnPropertyChanged(nameof(WeChatActivateDelayMs));
        OnPropertyChanged(nameof(WeChatKeyPressDelayMs));
    }

    // ---- Helpers ----

    private PushChannelConfig? GetServerChanChannel() =>
        Config.Push.Channels.FirstOrDefault(c =>
            c.Type.Equals("serverchan", StringComparison.OrdinalIgnoreCase));

    private PushChannelConfig GetOrCreateServerChanChannel()
    {
        var ch = GetServerChanChannel();
        if (ch != null) return ch;

        ch = new PushChannelConfig
        {
            Name = "Server酱 (微信推送)",
            Type = "serverchan",
            Enabled = false,
            Priority = 1
        };
        Config.Push.Channels.Add(ch);
        return ch;
    }

    private PushChannelConfig? GetAliyunChannel() =>
        Config.Push.Channels.FirstOrDefault(c =>
            c.Type.Equals("aliyun_vms", StringComparison.OrdinalIgnoreCase));

    private PushChannelConfig GetOrCreateAliyunChannel()
    {
        var ch = GetAliyunChannel();
        if (ch != null) return ch;

        ch = new PushChannelConfig
        {
            Name = "阿里云电话通知 (TTS)",
            Type = "aliyun_vms",
            Enabled = false,
            Priority = 0,
            // Sensible default — most users will want a single ${alertType}
            // placeholder. Override via the Settings UI when their TTS
            // template uses different variable names.
            TtsParam = "{\"alertType\":\"${alertType}\"}",
        };
        Config.Push.Channels.Add(ch);
        return ch;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
