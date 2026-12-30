using Microsoft.Extensions.Logging;
using SipLine.Plugin.Sdk;
using SipLine.Plugin.Sdk.Enums;
using SipLine.Plugin.Sdk.Models;
using SipLine.Plugin.Sdk.Licensing;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SipLine.Plugin.Testing
{
    public class MockPluginContext : IPluginContext
    {
        public IPluginSipService SipService { get; set; } = new MockSipService();
        public IPluginCallHistory CallHistory { get; set; } = new MockCallHistory();
        public IPluginContactService Contacts { get; set; } = new MockContactService();
        public IPluginAudioService Audio { get; set; } = new MockAudioService();
        public ILogger Logger { get; set; }
        public string PluginDataPath { get; set; } = Path.Combine(Path.GetTempPath(), "SipLineTest");
        public IPluginLocalization Localization { get; set; } = new MockLocalization();
        public IReadOnlyCollection<string> LicensedFeatures { get; set; } = new[] { "*" };

        public List<string> Notifications { get; } = new();
        public List<string> Logs { get; } = new();
        public Dictionary<string, object> Settings { get; } = new();
        public List<IPluginSearchProvider> SearchProviders { get; } = new();
        public List<(MenuArea Area, string Label)> ContextMenuOptions { get; } = new();

        public MockPluginContext()
        {
            Logger = new MockLogger(Logs);
        }

        public event Action<string>? OnLanguageChanged;
        public event Action? OnDevicesChanged;

        public void ShowNotification(string title, string message, NotificationSeverity severity = NotificationSeverity.Info)
        {
            Notifications.Add($"[{severity}] {title}: {message}");
        }

        public void ShowSnackbar(string message, SnackbarSeverity severity = SnackbarSeverity.Info)
        {
            Notifications.Add($"[Snackbar-{severity}] {message}");
        }

        public Task<bool> ShowDialogAsync(string title, string message, string primaryButton = "OK", string secondaryButton = "Cancel")
        {
            Logs.Add($"[Dialog] {title}: {message} ({primaryButton}/{secondaryButton})");
            return Task.FromResult(true); // Toujours true en mock
        }

        public Task<string?> ShowInputAsync(string title, string message, string defaultValue = "", string primaryButton = "OK", string secondaryButton = "Cancel")
        {
            Logs.Add($"[Input] {title}: {message} (Default: {defaultValue})");
            return Task.FromResult<string?>(defaultValue); // Retourne la valeur par défaut en mock
        }

        public void AddLog(string message, string level = "Info")
        {
            Logs.Add($"[{level}] {message}");
        }

        public void RegisterToolbarButton(PluginToolbarButton button) { }
        public void UnregisterToolbarButton(string buttonId) { }
        public void RegisterSettingsTab(PluginSettingsTab tab) { }
        public void UnregisterSettingsTab(string tabId) { }
        public void RegisterSidebarTab(PluginSidebarTab tab) { }
        public void UnregisterSidebarTab(string tabId) { }
        public void SelectSidebarTab(string tabId) { }

        public void RegisterSearchProvider(IPluginSearchProvider provider) => SearchProviders.Add(provider);
        public void UnregisterSearchProvider(string providerName) => SearchProviders.RemoveAll(p => p.ProviderName == providerName);

        public void RegisterContextMenuOption(MenuArea area, string label, Action<object> callback)
            => ContextMenuOptions.Add((area, label));

        public void OpenPluginView(PluginViewRequest request) { }
        public void ClosePluginView() { }

        public T? GetSetting<T>(string key, T? defaultValue = default)
        {
            if (Settings.TryGetValue(key, out var value))
            {
                return (T)Convert.ChangeType(value, typeof(T));
            }
            return defaultValue;
        }

        public void SetSetting<T>(string key, T value)
        {
            Settings[key] = value!;
        }

        public string GetLocalizedString(string key) => Localization.GetString(key);

        public void RegisterResource(System.Resources.ResourceManager resourceManager) { }

        public void RegisterSettingsFields(IEnumerable<PluginSettingsField> fields) { }

        public bool AreRequiredSettingsFilled => true;

        public bool IsDarkTheme { get; set; } = true;

        public string AppVersion { get; set; } = "1.0.0-mock";

        public bool HasLicensedFeature(string featureKey)
        {
            if (string.IsNullOrWhiteSpace(featureKey))
                return false;

            if (LicensedFeatures.Contains("*", StringComparer.OrdinalIgnoreCase))
                return true;

            return LicensedFeatures.Contains(featureKey.Trim(), StringComparer.OrdinalIgnoreCase);
        }

        public Task RunOnUIThread(Action action)
        {
            action();
            return Task.CompletedTask;
        }

        public Task<T> RunOnUIThread<T>(Func<T> function)
        {
            return Task.FromResult(function());
        }

        /// <summary>Rights in force; set it to simulate the user's earlier choice (SDK 1.4.0).</summary>
        public PluginPermissions GrantedPermissions { get; set; } = PluginPermissions.None;

        /// <summary>
        /// Answer of the simulated consent window: the rights the user ticks among those requested.
        /// Null simulates a window closed without answering. Defaults to granting everything requested.
        /// </summary>
        public Func<PluginPermissionRequest, PluginPermissions?> PermissionAnswer { get; set; } = request => request.Requested;

        /// <summary>Requests received by <see cref="RequestPermissionsAsync"/>.</summary>
        public List<PluginPermissionRequest> PermissionRequests { get; } = new();

        /// <inheritdoc />
        public event Action<PluginPermissions>? OnPermissionsChanged;

        /// <inheritdoc />
        public Task<PluginPermissions> RequestPermissionsAsync(PluginPermissionRequest request)
        {
            PermissionRequests.Add(request);
            var requested = request.Requested & PluginPermissions.All;
            if (!request.AlwaysAsk && (GrantedPermissions & requested) == requested)
                return Task.FromResult(GrantedPermissions);
            var answer = PermissionAnswer(request);
            if (answer != null)
            {
                var updated = (GrantedPermissions & ~requested) | (answer.Value & requested);
                if (updated != GrantedPermissions)
                {
                    GrantedPermissions = updated;
                    OnPermissionsChanged?.Invoke(updated);
                }
            }
            return Task.FromResult(GrantedPermissions);
        }

        /// <inheritdoc />
        public IPluginLineSettings LineSettings { get; set; } = new MockLineSettings();

        /// <inheritdoc />
        public IPluginDiagnostics Diagnostics { get; set; } = new MockDiagnostics();

        public void TriggerLanguageChanged(string lang) => OnLanguageChanged?.Invoke(lang);
        public void TriggerDevicesChanged() => OnDevicesChanged?.Invoke();

        private sealed class MockLogger(List<string> logs) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                logs.Add($"[{logLevel}] {formatter(state, exception)}");
            }
        }
    }

    public class MockSipService : IPluginSipService
    {
        public event Action<CallInfo>? OnCallIncoming;
        public event Action<CallEndedInfo>? OnCallEnded;
        public event Action<CallInfo>? OnCallOutgoing;
        public event Action<RegistrationStatus>? OnRegistrationChanged;
        public event Action<CallInfo>? OnCallAnswered;
        public event Action<CallInfo>? OnCallHeld;
        public event Action<CallInfo>? OnCallResumed;
        public event Action<DtmfInfo>? OnDtmfReceived;
        public event Action<bool>? OnDndChanged;
        public event Action<AudioFrame>? OnAudioFrameReceived;

        public RegistrationStatus RegistrationStatus { get; set; } = RegistrationStatus.Registered;
        public bool IsInCall { get; set; }
        public CallInfo? CurrentCall { get; set; }
        public string? SipUser { get; set; } = "1000";
        public bool IsDndEnabled
        {
            get => _isDndEnabled;
            set { _isDndEnabled = value; OnDndChanged?.Invoke(value); }
        }
        private bool _isDndEnabled;
        /// <summary>What the plugin answers for a Do Not Disturb call; the test calls it as SipLine would.</summary>
        public Func<string, bool>? TakesCallInDnd { get; set; }
        /// <summary>Where the plugin sends a Do Not Disturb call; the test calls it as SipLine would.</summary>
        public Func<string, string?>? ForwardsCallInDnd { get; set; }

        public Task<bool> MakeCallAsync(string destination)
        {
            OnCallOutgoing?.Invoke(new CallInfo { CalleeNumber = destination, Direction = CallDirection.Outgoing });
            return Task.FromResult(true);
        }

        public void SendDtmf(char digit)
        {
            OnDtmfReceived?.Invoke(new DtmfInfo { Digit = digit, DurationMs = 100 });
        }

        public Task HangupCallAsync(string callId) => Task.CompletedTask;
        public Task SetHoldAsync(string callId, bool hold) => Task.CompletedTask;
        public Task TransferCallAsync(string callId, string destination) => Task.CompletedTask;
        public Task AnswerCallAsync(string callId) => Task.CompletedTask;
        public Task SendAudioFrameAsync(string callId, AudioFrame frame) => Task.CompletedTask;
        public Task StartAudioStreamAsync(string callId)
        {
            IsAudioStreaming = true;
            return Task.CompletedTask;
        }
        public Task StopAudioStreamAsync(string callId)
        {
            IsAudioStreaming = false;
            return Task.CompletedTask;
        }

        public bool IsAudioStreaming { get; set; }

        public void TriggerIncomingCall(string from, string to)
        {
            var info = new CallInfo { CallerNumber = from, CalleeNumber = to, Direction = CallDirection.Incoming };
            CurrentCall = info;
            IsInCall = true;
            OnCallIncoming?.Invoke(info);
        }

        public void TriggerCallEnded()
        {
            if (CurrentCall != null)
            {
                OnCallEnded?.Invoke(new CallEndedInfo { Call = CurrentCall, Reason = CallEndReason.Normal });
                CurrentCall = null;
                IsInCall = false;
            }
        }

        public void TriggerRegistrationChanged(RegistrationStatus status) => OnRegistrationChanged?.Invoke(status);
        public void TriggerCallAnswered(CallInfo call) => OnCallAnswered?.Invoke(call);
        public void TriggerCallHeld(CallInfo call) => OnCallHeld?.Invoke(call);
        public void TriggerCallResumed(CallInfo call) => OnCallResumed?.Invoke(call);
        public void TriggerAudioFrame(AudioFrame frame) => OnAudioFrameReceived?.Invoke(frame);

        /// <summary>
        /// Clears all event subscriptions.
        /// </summary>
        public void Reset()
        {
            OnCallIncoming = null;
            OnCallEnded = null;
            OnCallOutgoing = null;
            OnRegistrationChanged = null;
            OnCallAnswered = null;
            OnCallHeld = null;
            OnCallResumed = null;
            OnDtmfReceived = null;
            OnDndChanged = null;
            OnAudioFrameReceived = null;
            IsAudioStreaming = false;
        }
    }

    public class MockCallHistory : IPluginCallHistory
    {
        public int TotalCount => 0;
        public event Action<CallHistoryEntry>? OnCallAdded;

        public void TriggerCallAdded(CallHistoryEntry entry) => OnCallAdded?.Invoke(entry);

        public IReadOnlyList<CallHistoryEntry> GetRecentCalls(int count = 50) => new List<CallHistoryEntry>();
        public IReadOnlyList<CallHistoryEntry> GetCallsBetween(DateTime from, DateTime to) => new List<CallHistoryEntry>();
        public IReadOnlyList<CallHistoryEntry> GetCallsForNumber(string phoneNumber) => new List<CallHistoryEntry>();

        public void Reset()
        {
            OnCallAdded = null;
        }
    }

    public class MockContactService : IPluginContactService
    {
        public List<PluginContact> LocalContacts { get; } = new();
        public Task<IEnumerable<PluginContact>> GetContactsAsync() => Task.FromResult((IEnumerable<PluginContact>)LocalContacts);
        public Task AddContactAsync(PluginContact contact) { LocalContacts.Add(contact); return Task.CompletedTask; }
        public Task UpdateContactAsync(PluginContact contact) { return Task.CompletedTask; }
        public Task DeleteContactAsync(string contactId) { LocalContacts.RemoveAll(c => c.Id == contactId); return Task.CompletedTask; }
    }

    public class MockAudioService : IPluginAudioService
    {
        public int Volume { get; set; } = 100;
        public bool IsMuted { get; private set; }
        public void SetMute(bool mute) { IsMuted = mute; OnMuteChanged?.Invoke(mute); }
        public event Action<int>? OnVolumeChanged;
        public event Action<bool>? OnMuteChanged;
        public void TriggerVolumeChanged(int vol) => OnVolumeChanged?.Invoke(vol);
    }

    public class MockLocalization : IPluginLocalization
    {
        public CultureInfo CurrentCulture { get; set; } = CultureInfo.CurrentUICulture;
        public string GetString(string key) => key;
        public string GetString(string key, params object[] args) => string.Format(key, args);
    }

    /// <summary>
    /// In-memory SIP line settings for plugin tests (SDK 1.4.0). It does not check permissions.
    /// </summary>
    public class MockLineSettings : IPluginLineSettings
    {
        /// <summary>Accounts returned by <see cref="GetAccounts"/>.</summary>
        public List<PluginSipAccount> Accounts { get; } = new();

        /// <summary>Updates received.</summary>
        public List<PluginSipAccountUpdate> Updates { get; } = new();

        /// <summary>Result returned by <see cref="ApplyAndWaitForRegistrationAsync"/>.</summary>
        public PluginRegistrationResult NextRegistrationResult { get; set; } = new() { State = PluginRegistrationState.Registered };

        /// <summary>Result returned by <see cref="TestRegistrationAsync"/>.</summary>
        public PluginRegistrationTestResult NextTestResult { get; set; } = new() { Success = true, Message = "OK" };

        /// <inheritdoc />
        public string? ActiveAccountId { get; set; }

        /// <inheritdoc />
        public IReadOnlyList<PluginSipAccount> GetAccounts() => Accounts.ToList();

        /// <inheritdoc />
        public Task<PluginSipAccount> UpdateAccountAsync(PluginSipAccountUpdate update)
        {
            Updates.Add(update);
            var account = Accounts.FirstOrDefault(a => a.Id == update.AccountId);
            if (account == null)
            {
                account = new PluginSipAccount { Id = update.AccountId ?? Guid.NewGuid().ToString("N")[..8], IsEnabled = true };
                Accounts.Add(account);
            }
            if (update.Transport != null) account.Transport = update.Transport.Value;
            if (update.SrtpEnabled != null) account.SrtpEnabled = update.SrtpEnabled.Value;
            if (update.ServerHost != null) account.ServerHost = update.ServerHost;
            if (update.ServerPort != null) account.ServerPort = update.ServerPort == 0 ? null : update.ServerPort;
            if (update.NewPassword != null) account.HasPassword = update.NewPassword.Length > 0;
            return Task.FromResult(account);
        }

        /// <inheritdoc />
        public Task SetActiveAccountAsync(string accountId)
        {
            ActiveAccountId = accountId;
            return Task.CompletedTask;
        }

        /// <inheritdoc />
        public Task<PluginRegistrationResult> ApplyAndWaitForRegistrationAsync(string? accountId, TimeSpan timeout, CancellationToken cancellationToken = default)
            => Task.FromResult(NextRegistrationResult);

        /// <inheritdoc />
        public Task<PluginRegistrationTestResult> TestRegistrationAsync() => Task.FromResult(NextTestResult);
    }

    /// <summary>
    /// In-memory diagnostics for plugin tests (SDK 1.4.0). It does not check permissions.
    /// </summary>
    public class MockDiagnostics : IPluginDiagnostics
    {
        /// <summary>SIP messages returned by <see cref="GetSipTrace"/>.</summary>
        public List<PluginSipTraceEntry> Trace { get; } = new();

        /// <summary>Outcome returned by <see cref="GetCallMedia"/>.</summary>
        public PluginCallMediaInfo? CallMedia { get; set; }

        /// <summary>Outcomes returned by <see cref="GetRegistrationEvents"/>.</summary>
        public List<PluginRegistrationEvent> Registrations { get; } = new();

        /// <summary>Lines returned by <see cref="GetRecentLogs"/>.</summary>
        public List<PluginLogEntry> Logs { get; } = new();

        /// <inheritdoc />
        public IReadOnlyList<PluginSipTraceEntry> GetSipTrace(int maxCount = 100, string? callId = null)
            => Trace.Where(t => callId == null || t.CallId == callId).TakeLast(Math.Max(1, maxCount)).ToList();

        /// <inheritdoc />
        public PluginCallMediaInfo? GetCallMedia(string? callId = null) => CallMedia;

        /// <inheritdoc />
        public IReadOnlyList<PluginRegistrationEvent> GetRegistrationEvents(int maxCount = 50)
            => Registrations.TakeLast(Math.Max(1, maxCount)).ToList();

        /// <inheritdoc />
        public IReadOnlyList<PluginLogEntry> GetRecentLogs(int maxCount = 200) => Logs.TakeLast(Math.Max(1, maxCount)).ToList();
    }
}
