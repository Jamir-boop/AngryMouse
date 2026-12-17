using Microsoft.Win32;
using rattlepop.Util;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace rattlepop.Licensing
{
    internal enum LicenseStatus
    {
        Trial,
        Licensed,
        Expired,
        StorageError
    }

    internal static class LicenseState
    {
        private const int SchemaVersion = 3;
        private const int MaxStateBytes = 64 * 1024;
        private const int MaxProtectedKeyLength = 4096;
        private const int MaxLicenseKeyLength = 256;
        private const int MaxInstanceIdLength = 256;
        private const string RegistryPath = @"Software\rattlepop\License";
        private const string FirstRunValueName = "FirstRunUtc";
        private const string LastSeenValueName = "LastSeenUtc";
        private const string ReenterKeyMessage = "rattlepop now uses a new license server. Enter your license key again to activate.";
        private static readonly TimeSpan TrialLength = TimeSpan.FromDays(14);
        private static readonly TimeSpan RefreshAfter = TimeSpan.FromDays(10);
        private static readonly TimeSpan WarnAfter = TimeSpan.FromDays(20);
        private static readonly TimeSpan RequireAfter = TimeSpan.FromDays(30);
        private static readonly TimeSpan RefreshRetry = TimeSpan.FromDays(1);
        private static readonly TimeSpan PersistInterval = TimeSpan.FromHours(1);
        private static readonly byte[] ProtectionEntropy = Encoding.UTF8.GetBytes("rattlepop-license-v1");
        private static readonly object SyncRoot = new object();
        private static readonly SemaphoreSlim OperationLock = new SemaphoreSlim(1, 1);

        private static LicenseData _data;
        private static string _licenseKey;
        private static DateTime _firstRunUtc;
        private static DateTime _lastSeenUtc;
        private static DateTime _lastPersistedUtc;
        private static LicenseStatus _status;
        private static bool _isAllowed;
        private static bool _isTrialActive;
        private static int _trialDaysRemaining;
        private static string _message = string.Empty;
        private static bool _initialized;

        public static event EventHandler Changed;

        public static LicenseStatus Status
        {
            get { lock (SyncRoot) return _status; }
        }

        public static bool IsAllowed
        {
            get { lock (SyncRoot) return _isAllowed; }
        }

        public static bool IsLicensed
        {
            get { lock (SyncRoot) return _status == LicenseStatus.Licensed; }
        }

        public static bool HasActivatedLicense
        {
            get
            {
                lock (SyncRoot)
                {
                    return !string.IsNullOrWhiteSpace(_licenseKey) &&
                           _data != null &&
                           !string.IsNullOrWhiteSpace(_data.InstanceId);
                }
            }
        }

        public static bool TrialExpiryNotified
        {
            get { lock (SyncRoot) return _data != null && _data.TrialExpiryNotified; }
        }

        public static bool ProviderConfigured => LicenseService.IsConfigured;

        public static bool HasLocalState => File.Exists(LicensePath) || File.Exists(BackupPath);

        public static bool IsActivationDenied(bool isStarting)
        {
            return ShouldDenyActivation(isStarting, IsAllowed);
        }

        public static int GetDeactivationExitCode(LicenseOperationResult result)
        {
            return result != null && result.IsSuccess ? 0 : 2;
        }

        public static string Message
        {
            get { lock (SyncRoot) return _message; }
        }

        public static string EntitlementDetailsText
        {
            get
            {
                lock (SyncRoot)
                {
                    if (string.IsNullOrWhiteSpace(_licenseKey) || _data == null)
                    {
                        return string.Empty;
                    }

                    DateTime lastValidatedUtc;
                    var plan = ParsePlan(_data.PlanKind);
                    var planText = PlanText(plan);
                    return TryParseUtc(_data.LastValidatedUtc, out lastValidatedUtc)
                        ? planText + " · Last checked " + lastValidatedUtc.ToLocalTime().ToString("d", CultureInfo.CurrentCulture)
                        : planText;
                }
            }
        }

        public static string StatusText
        {
            get
            {
                lock (SyncRoot)
                {
                    switch (_status)
                    {
                        case LicenseStatus.Licensed:
                            return PlanText(_data == null ? LicensePlanKind.Unknown : ParsePlan(_data.PlanKind));
                        case LicenseStatus.Trial:
                            return "Trial — " + _trialDaysRemaining +
                                   (_trialDaysRemaining == 1 ? " day remaining" : " days remaining");
                        case LicenseStatus.StorageError:
                            return "License data needs attention";
                        default:
                            return !string.IsNullOrWhiteSpace(_licenseKey)
                                ? "License refresh required"
                                : "Trial expired — activate rattlepop";
                    }
                }
            }
        }

        public static void Initialize()
        {
            lock (SyncRoot)
            {
                if (_initialized)
                {
                    return;
                }

                _initialized = true;
                var now = DateTime.UtcNow;
                var loadWarning = string.Empty;
                var hadLocalState = HasLocalState;
                var loadedData = LoadData(ref loadWarning);
                _data = loadedData ?? new LicenseData
                {
                    SchemaVersion = SchemaVersion,
                    InstallId = Guid.NewGuid().ToString("D")
                };

                if (hadLocalState && loadedData == null)
                {
                    _status = LicenseStatus.StorageError;
                }

                Guid installId;
                if (!Guid.TryParse(_data.InstallId, out installId))
                {
                    _data.InstallId = Guid.NewGuid().ToString("D");
                }
                else
                {
                    _data.InstallId = installId.ToString("D");
                }

                DateTime fileFirstRun;
                DateTime fileLastSeen;
                DateTime registryFirstRun;
                DateTime registryLastSeen;
                TryParseUtc(_data.FirstRunUtc, out fileFirstRun);
                TryParseUtc(_data.LastSeenUtc, out fileLastSeen);
                ReadRegistryTimes(out registryFirstRun, out registryLastSeen);

                _firstRunUtc = Earliest(fileFirstRun, registryFirstRun, now);
                _lastSeenUtc = Latest(fileLastSeen, registryLastSeen, now);
                if (_firstRunUtc > _lastSeenUtc)
                {
                    _firstRunUtc = _lastSeenUtc;
                }

                var clearedLegacyActivation = MigrateLegacyActivation(_data);
                _data.SchemaVersion = SchemaVersion;
                _data.FirstRunUtc = FormatUtc(_firstRunUtc);
                _data.LastSeenUtc = FormatUtc(_lastSeenUtc);
                _lastPersistedUtc = now;
                _message = clearedLegacyActivation && string.IsNullOrEmpty(loadWarning) ? ReenterKeyMessage : loadWarning;

                if (!string.IsNullOrWhiteSpace(_data.ProtectedLicenseKey) ||
                    !string.IsNullOrWhiteSpace(_data.InstanceId))
                {
                    if (string.IsNullOrWhiteSpace(_data.ProtectedLicenseKey) ||
                        string.IsNullOrWhiteSpace(_data.InstanceId) ||
                        _data.ProtectedLicenseKey.Length > MaxProtectedKeyLength ||
                        _data.InstanceId.Length > MaxInstanceIdLength ||
                        !TryUnprotect(_data.ProtectedLicenseKey, out _licenseKey) ||
                        _licenseKey.Length > MaxLicenseKeyLength)
                    {
                        _status = LicenseStatus.StorageError;
                        _message = "The saved license could not be read. Contact support before activating again.";
                    }
                }

                RefreshSnapshot(now);
                if (_status != LicenseStatus.StorageError && !TryPersistLocked())
                {
                    _status = LicenseStatus.StorageError;
                    _message = "rattlepop could not save the local license state.";
                    RefreshSnapshot(now);
                }
            }
        }

        public static void ObserveClock()
        {
            bool changed;
            lock (SyncRoot)
            {
                EnsureInitialized();
                var previousStatus = _status;
                var previousDays = _trialDaysRemaining;
                var now = DateTime.UtcNow;
                if (now > _lastSeenUtc)
                {
                    _lastSeenUtc = now;
                    _data.LastSeenUtc = FormatUtc(now);
                }

                RefreshSnapshot(now);
                changed = previousStatus != _status || previousDays != _trialDaysRemaining;
                if (_status != LicenseStatus.StorageError && now - _lastPersistedUtc >= PersistInterval)
                {
                    if (TryPersistLocked())
                    {
                        _lastPersistedUtc = now;
                    }
                }
            }

            if (changed)
            {
                RaiseChanged();
            }
        }

        public static void Shutdown()
        {
            lock (SyncRoot)
            {
                if (!_initialized)
                {
                    return;
                }

                if (_status == LicenseStatus.StorageError)
                {
                    return;
                }

                var now = DateTime.UtcNow;
                if (now > _lastSeenUtc)
                {
                    _lastSeenUtc = now;
                    _data.LastSeenUtc = FormatUtc(now);
                }

                TryPersistLocked();
            }
        }

        public static async Task<LicenseOperationResult> ActivateAsync(string licenseKey)
        {
            await OperationLock.WaitAsync().ConfigureAwait(false);
            try
            {
                string installId;
                string stateError;
                lock (SyncRoot)
                {
                    EnsureInitialized();
                    stateError = _status == LicenseStatus.StorageError ? _message : null;
                    installId = _data.InstallId;
                }

                if (stateError != null)
                {
                    return SetMessage(new LicenseOperationResult(LicenseOperationStatus.Error, stateError));
                }

                var trimmedKey = (licenseKey ?? string.Empty).Trim();
                var result = await LicenseService.ActivateAsync(trimmedKey, installId).ConfigureAwait(false);
                if (!result.IsSuccess)
                {
                    return SetMessage(result);
                }

                string protectedKey;
                try
                {
                    protectedKey = Convert.ToBase64String(ProtectedData.Protect(
                        Encoding.UTF8.GetBytes(trimmedKey),
                        ProtectionEntropy,
                        DataProtectionScope.CurrentUser));
                }
                catch (CryptographicException)
                {
                    await LicenseService.DeactivateAsync(trimmedKey, result.InstanceId).ConfigureAwait(false);
                    return SetMessage(new LicenseOperationResult(
                        LicenseOperationStatus.Error,
                        "Windows could not protect the license key."));
                }

                lock (SyncRoot)
                {
                    var candidate = _data.Clone();
                    candidate.ProtectedLicenseKey = protectedKey;
                    candidate.InstanceId = result.InstanceId;
                    candidate.PlanKind = result.PlanKind.ToString();
                    candidate.LastValidatedUtc = FormatUtc(DateTime.UtcNow);
                    candidate.LastValidationAttemptUtc = candidate.LastValidatedUtc;
                    candidate.EntitlementInvalid = false;
                    candidate.ValidationWarningNotified = false;
                    if (!TryWriteCandidateLocked(candidate))
                    {
                        result = new LicenseOperationResult(
                            LicenseOperationStatus.Error,
                            "The license activated online but could not be saved locally.",
                            result.InstanceId);
                    }
                    else
                    {
                        _data = candidate;
                        _licenseKey = trimmedKey;
                        _message = result.Message;
                        RefreshSnapshot(DateTime.UtcNow);
                    }
                }

                if (!result.IsSuccess)
                {
                    await LicenseService.DeactivateAsync(trimmedKey, result.InstanceId).ConfigureAwait(false);
                    return SetMessage(result);
                }

                RaiseChanged();
                return result;
            }
            finally
            {
                OperationLock.Release();
            }
        }

        public static async Task<LicenseOperationResult> DeactivateAsync()
        {
            await OperationLock.WaitAsync().ConfigureAwait(false);
            try
            {
                string key;
                string instanceId;
                string stateError;
                lock (SyncRoot)
                {
                    EnsureInitialized();
                    stateError = _status == LicenseStatus.StorageError ? _message : null;
                    key = _licenseKey;
                    instanceId = _data.InstanceId;
                }

                if (stateError != null)
                {
                    return SetMessage(new LicenseOperationResult(LicenseOperationStatus.Error, stateError));
                }

                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(instanceId))
                {
                    return SetMessage(new LicenseOperationResult(LicenseOperationStatus.Success, "No active license."));
                }

                var result = await LicenseService.DeactivateAsync(key, instanceId).ConfigureAwait(false);
                if (ShouldRetainLocalActivation(result))
                {
                    return SetMessage(result);
                }

                var stateSaved = false;
                lock (SyncRoot)
                {
                    var candidate = _data.Clone();
                    candidate.ProtectedLicenseKey = null;
                    candidate.InstanceId = null;
                    candidate.PlanKind = null;
                    candidate.LastValidatedUtc = null;
                    candidate.LastValidationAttemptUtc = null;
                    candidate.EntitlementInvalid = false;
                    candidate.ValidationWarningNotified = false;
                    if (TryWriteCandidateLocked(candidate))
                    {
                        _data = candidate;
                        _licenseKey = null;
                        _message = result.Message;
                        RefreshSnapshot(DateTime.UtcNow);
                        stateSaved = true;
                    }
                }

                if (!stateSaved)
                {
                    return SetMessage(new LicenseOperationResult(
                        LicenseOperationStatus.Error,
                        "The license was deactivated online but local state could not be updated."));
                }

                RaiseChanged();
                return result;
            }
            finally
            {
                OperationLock.Release();
            }
        }

        public static async Task<LicenseOperationResult> ValidateForUpdateAsync()
        {
            lock (SyncRoot)
            {
                EnsureInitialized();
                RefreshSnapshot(DateTime.UtcNow);
                if (_isTrialActive)
                {
                    return new LicenseOperationResult(LicenseOperationStatus.Success, "Trial update allowed.");
                }

                if (_status != LicenseStatus.Licensed)
                {
                    return new LicenseOperationResult(LicenseOperationStatus.Invalid, "Activate rattlepop to download updates.");
                }
            }

            return await RefreshLicenseAsync(true).ConfigureAwait(false);
        }

        public static async Task<LicenseOperationResult> RefreshLicenseAsync(bool force)
        {
            await OperationLock.WaitAsync().ConfigureAwait(false);
            try
            {
                string key;
                string instanceId;
                DateTime lastValidatedUtc;
                DateTime lastAttemptUtc;
                var now = DateTime.UtcNow;
                lock (SyncRoot)
                {
                    EnsureInitialized();
                    key = _licenseKey;
                    instanceId = _data.InstanceId;
                    TryParseUtc(_data.LastValidatedUtc, out lastValidatedUtc);
                    TryParseUtc(_data.LastValidationAttemptUtc, out lastAttemptUtc);

                    if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(instanceId))
                    {
                        return new LicenseOperationResult(LicenseOperationStatus.Invalid, "No active license.");
                    }

                    if (!force && !ShouldRefresh(lastValidatedUtc, lastAttemptUtc, now))
                    {
                        return new LicenseOperationResult(LicenseOperationStatus.Success, "License refresh is not due.");
                    }

                    _data.LastValidationAttemptUtc = FormatUtc(now);
                    TryPersistLocked();
                }

                var result = await LicenseService.ValidateAsync(key, instanceId).ConfigureAwait(false);
                var warningRaised = false;
                lock (SyncRoot)
                {
                    if (result.IsSuccess)
                    {
                        _data.PlanKind = result.PlanKind.ToString();
                        _data.LastValidatedUtc = FormatUtc(now);
                        _data.EntitlementInvalid = false;
                        _data.ValidationWarningNotified = false;
                        _message = result.Message;
                    }
                    else if (result.Status == LicenseOperationStatus.Invalid)
                    {
                        _data.EntitlementInvalid = true;
                        _message = result.Message;
                    }
                    else
                    {
                        if (ShouldWarn(lastValidatedUtc, now) && !_data.ValidationWarningNotified)
                        {
                            _data.ValidationWarningNotified = true;
                            _message = "Connect to the internet to refresh your license before offline access ends.";
                            warningRaised = true;
                        }
                    }

                    RefreshSnapshot(now);
                    if (!TryPersistLocked())
                    {
                        _status = LicenseStatus.StorageError;
                        _message = "rattlepop could not save the local license state.";
                        RefreshSnapshot(now);
                        result = new LicenseOperationResult(LicenseOperationStatus.Error, _message);
                    }
                }

                RaiseChanged();
                return warningRaised
                    ? new LicenseOperationResult(LicenseOperationStatus.Unavailable, _message)
                    : result;
            }
            finally
            {
                OperationLock.Release();
            }
        }

        public static void MarkTrialExpiryNotified()
        {
            lock (SyncRoot)
            {
                EnsureInitialized();
                if (_data.TrialExpiryNotified)
                {
                    return;
                }

                _data.TrialExpiryNotified = true;
                TryPersistLocked();
            }
        }

        [Conditional("DEBUG")]
        public static void RunDebugSelfCheck()
        {
            var first = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var active = EvaluateTrial(first, first.AddDays(2), first.AddDays(1));
            var rollbackProtected = EvaluateTrial(first, first.AddDays(1), first.AddDays(2));
            var expired = EvaluateTrial(first, first.AddDays(14), first.AddDays(1));
            DateTime parsed;
            if (!active.IsActive || active.DaysRemaining != 12 ||
                !rollbackProtected.IsActive || rollbackProtected.DaysRemaining != 12 ||
                expired.IsActive || expired.DaysRemaining != 0 ||
                !TryParseUtc(FormatUtc(first), out parsed) || parsed != first)
            {
                throw new InvalidOperationException("License state self-check failed: trial clock.");
            }

            var trial = EvaluateSnapshot(false, false, false, first, first, first.AddDays(1), DateTime.MinValue, false);
            var licensed = EvaluateSnapshot(false, true, true, first, first, first.AddDays(8), first, false);
            var expiredState = EvaluateSnapshot(false, false, false, first, first, first.AddDays(14), DateTime.MinValue, false);
            var refreshExpired = EvaluateSnapshot(false, true, true, first, first, first.AddDays(30), first, false);
            var revoked = EvaluateSnapshot(false, true, true, first, first, first.AddDays(1), first, true);
            var storageError = EvaluateSnapshot(true, true, true, first, first, first, first, false);
            if (trial.Status != LicenseStatus.Trial || !trial.IsAllowed || !trial.IsTrialActive ||
                licensed.Status != LicenseStatus.Licensed || !licensed.IsAllowed || licensed.IsTrialActive ||
                expiredState.Status != LicenseStatus.Expired || expiredState.IsAllowed ||
                refreshExpired.Status != LicenseStatus.Expired || refreshExpired.IsAllowed ||
                revoked.Status != LicenseStatus.Expired || revoked.IsAllowed ||
                storageError.Status != LicenseStatus.StorageError || storageError.IsAllowed ||
                ShouldRefresh(first, first.AddDays(9), first.AddDays(9)) ||
                !ShouldRefresh(first, first.AddDays(9), first.AddDays(10)) ||
                ShouldRefresh(first, first.AddDays(10), first.AddDays(10.5)) ||
                !ShouldRefresh(first, first.AddDays(10), first.AddDays(11)) ||
                ShouldWarn(first, first.AddDays(19.99)) ||
                !ShouldWarn(first, first.AddDays(20)) ||
                !ShouldDenyActivation(true, false) || ShouldDenyActivation(false, false) ||
                GetDeactivationExitCode(new LicenseOperationResult(LicenseOperationStatus.Success, string.Empty)) != 0 ||
                GetDeactivationExitCode(new LicenseOperationResult(LicenseOperationStatus.Unavailable, string.Empty)) != 2 ||
                !ShouldRetainLocalActivation(new LicenseOperationResult(LicenseOperationStatus.Unavailable, string.Empty)))
            {
                throw new InvalidOperationException("License state self-check failed: state transitions.");
            }

            var protectedValue = Convert.ToBase64String(ProtectedData.Protect(
                Encoding.UTF8.GetBytes("test-key"),
                ProtectionEntropy,
                DataProtectionScope.CurrentUser));
            string clearValue;
            if (!TryUnprotect(protectedValue, out clearValue) || clearValue != "test-key")
            {
                throw new InvalidOperationException("License state self-check failed: DPAPI.");
            }

            var root = Path.Combine(Path.GetTempPath(), "rattlepop-license-self-check-" + Guid.NewGuid().ToString("N"));
            var path = Path.Combine(root, "license.json");
            var backup = path + ".bak";
            Directory.CreateDirectory(root);
            try
            {
                var data = new LicenseData
                {
                    SchemaVersion = SchemaVersion,
                    InstallId = "install-1",
                    ProtectedLicenseKey = protectedValue,
                    InstanceId = "instance-1",
                    FirstRunUtc = FormatUtc(first),
                    LastSeenUtc = FormatUtc(first)
                };
                WriteData(path, backup, data);
                File.Copy(path, backup);
                File.WriteAllText(path, "broken");
                LicenseData loaded;
                if (TryReadData(path, out loaded) ||
                    !TryReadData(backup, out loaded) ||
                    loaded.InstallId != "install-1" ||
                    loaded.InstanceId != "instance-1" ||
                    !TryUnprotect(loaded.ProtectedLicenseKey, out clearValue) ||
                    clearValue != "test-key")
                {
                    throw new InvalidOperationException("License state self-check failed: backup recovery.");
                }

                var trialPath = Path.Combine(root, "v2-trial.json");
                WriteData(trialPath, trialPath + ".bak", new LicenseData
                {
                    SchemaVersion = 2,
                    InstallId = "install-2",
                    FirstRunUtc = FormatUtc(first),
                    LastSeenUtc = FormatUtc(first.AddDays(3)),
                    TrialExpiryNotified = true
                });
                DateTime loadedFirstRun;
                DateTime loadedLastSeen;
                if (!TryReadData(trialPath, out loaded) ||
                    MigrateLegacyActivation(loaded) ||
                    !TryParseUtc(loaded.FirstRunUtc, out loadedFirstRun) ||
                    !TryParseUtc(loaded.LastSeenUtc, out loadedLastSeen))
                {
                    throw new InvalidOperationException("License state self-check failed: version 2 trial load.");
                }

                var trialState = EvaluateSnapshot(false, false, false, loadedFirstRun, loadedLastSeen, first.AddDays(3), DateTime.MinValue, false);
                if (loaded.InstallId != "install-2" ||
                    !loaded.TrialExpiryNotified ||
                    trialState.Status != LicenseStatus.Trial ||
                    trialState.TrialDaysRemaining != 11)
                {
                    throw new InvalidOperationException("License state self-check failed: version 2 trial migration.");
                }

                var licensedPath = Path.Combine(root, "v2-licensed.json");
                WriteData(licensedPath, licensedPath + ".bak", new LicenseData
                {
                    SchemaVersion = 2,
                    InstallId = "install-3",
                    ProtectedLicenseKey = protectedValue,
                    InstanceId = "lemon-instance",
                    FirstRunUtc = FormatUtc(first),
                    LastSeenUtc = FormatUtc(first.AddDays(20)),
                    PlanKind = LicensePlanKind.Lifetime.ToString(),
                    VariantId = 2008206,
                    LastValidatedUtc = FormatUtc(first.AddDays(19)),
                    EntitlementInvalid = true
                });
                if (!TryReadData(licensedPath, out loaded) ||
                    !MigrateLegacyActivation(loaded) ||
                    MigrateLegacyActivation(loaded) ||
                    loaded.InstallId != "install-3" ||
                    loaded.FirstRunUtc != FormatUtc(first) ||
                    loaded.ProtectedLicenseKey != null ||
                    loaded.InstanceId != null ||
                    loaded.VariantId != 0 ||
                    loaded.PlanKind != null ||
                    loaded.LastValidatedUtc != null ||
                    loaded.EntitlementInvalid ||
                    EvaluateSnapshot(
                        false,
                        loaded.ProtectedLicenseKey != null,
                        loaded.InstanceId != null,
                        first,
                        first.AddDays(20),
                        first.AddDays(20),
                        DateTime.MinValue,
                        loaded.EntitlementInvalid).Status != LicenseStatus.Expired)
                {
                    throw new InvalidOperationException("License state self-check failed: version 2 licensed migration.");
                }

                var futurePath = Path.Combine(root, "future.json");
                WriteData(futurePath, futurePath + ".bak", new LicenseData { SchemaVersion = SchemaVersion + 1, InstallId = "install-4" });
                if (TryReadData(futurePath, out loaded))
                {
                    throw new InvalidOperationException("License state self-check failed: future schema accepted.");
                }

                var oversizedPath = Path.Combine(root, "oversized.json");
                File.WriteAllBytes(oversizedPath, new byte[MaxStateBytes + 1]);
                if (TryReadData(oversizedPath, out loaded))
                {
                    throw new InvalidOperationException("License state self-check failed: oversized state accepted.");
                }
            }
            finally
            {
                try { Directory.Delete(root, true); } catch { }
            }

            var registryPath = RegistryPath + "-self-check-" + Guid.NewGuid().ToString("N");
            try
            {
                if (!WriteRegistryTimes(registryPath, first, first.AddDays(1)))
                {
                    throw new InvalidOperationException("License state self-check failed: registry persistence.");
                }
            }
            finally
            {
                try { Registry.CurrentUser.DeleteSubKeyTree(registryPath, false); } catch { }
            }
        }

        private static LicenseOperationResult SetMessage(LicenseOperationResult result)
        {
            lock (SyncRoot)
            {
                _message = result.Message;
            }

            RaiseChanged();
            return result;
        }

        private static void RefreshSnapshot(DateTime nowUtc)
        {
            DateTime lastValidatedUtc;
            TryParseUtc(_data.LastValidatedUtc, out lastValidatedUtc);
            var snapshot = EvaluateSnapshot(
                _status == LicenseStatus.StorageError,
                !string.IsNullOrWhiteSpace(_licenseKey),
                !string.IsNullOrWhiteSpace(_data.InstanceId),
                _firstRunUtc,
                _lastSeenUtc,
                nowUtc,
                lastValidatedUtc,
                _data.EntitlementInvalid);
            _status = snapshot.Status;
            _isAllowed = snapshot.IsAllowed;
            _isTrialActive = snapshot.IsTrialActive;
            _trialDaysRemaining = snapshot.TrialDaysRemaining;
            if (snapshot.Status == LicenseStatus.Expired &&
                !string.IsNullOrWhiteSpace(_licenseKey) &&
                string.IsNullOrWhiteSpace(_message))
            {
                _message = _data.EntitlementInvalid
                    ? "This license is no longer valid. Refresh it or contact support."
                    : "Connect to the internet and refresh your license to continue.";
            }
        }

        private static LicenseSnapshot EvaluateSnapshot(
            bool hasStorageError,
            bool hasLicenseKey,
            bool hasInstanceId,
            DateTime firstRunUtc,
            DateTime lastSeenUtc,
            DateTime nowUtc,
            DateTime lastValidatedUtc,
            bool entitlementInvalid)
        {
            if (hasStorageError)
            {
                return new LicenseSnapshot(LicenseStatus.StorageError, false, false, 0);
            }

            var trial = EvaluateTrial(firstRunUtc, lastSeenUtc, nowUtc);
            if (hasLicenseKey && hasInstanceId)
            {
                if (entitlementInvalid ||
                    lastValidatedUtc == DateTime.MinValue ||
                    nowUtc - lastValidatedUtc >= RequireAfter)
                {
                    return new LicenseSnapshot(LicenseStatus.Expired, false, false, trial.DaysRemaining);
                }

                return new LicenseSnapshot(LicenseStatus.Licensed, true, false, trial.DaysRemaining);
            }

            return new LicenseSnapshot(
                trial.IsActive ? LicenseStatus.Trial : LicenseStatus.Expired,
                trial.IsActive,
                trial.IsActive,
                trial.DaysRemaining);
        }

        // Activations from schema 2 and lower belong to the old provider; the trial clock and install ID stay.
        private static bool MigrateLegacyActivation(LicenseData data)
        {
            if (data.SchemaVersion >= SchemaVersion)
            {
                return false;
            }

            var hadActivation = !string.IsNullOrWhiteSpace(data.ProtectedLicenseKey) ||
                                !string.IsNullOrWhiteSpace(data.InstanceId);
            data.ProtectedLicenseKey = null;
            data.InstanceId = null;
            data.VariantId = 0;
            data.PlanKind = null;
            data.LastValidatedUtc = null;
            data.LastValidationAttemptUtc = null;
            data.EntitlementInvalid = false;
            data.ValidationWarningNotified = false;
            return hadActivation;
        }

        private static bool ShouldDenyActivation(bool isStarting, bool isAllowed)
        {
            return isStarting && !isAllowed;
        }

        private static bool ShouldRetainLocalActivation(LicenseOperationResult result)
        {
            return result == null || !result.IsSuccess;
        }

        private static bool ShouldRefresh(DateTime lastValidatedUtc, DateTime lastAttemptUtc, DateTime nowUtc)
        {
            if (lastValidatedUtc == DateTime.MinValue)
            {
                return true;
            }

            return nowUtc - lastValidatedUtc >= RefreshAfter &&
                   (lastAttemptUtc == DateTime.MinValue || nowUtc - lastAttemptUtc >= RefreshRetry);
        }

        private static bool ShouldWarn(DateTime lastValidatedUtc, DateTime nowUtc)
        {
            return lastValidatedUtc == DateTime.MinValue || nowUtc - lastValidatedUtc >= WarnAfter;
        }

        private static LicensePlanKind ParsePlan(string value)
        {
            LicensePlanKind plan;
            return Enum.TryParse(value, true, out plan) ? plan : LicensePlanKind.Unknown;
        }

        private static string PlanText(LicensePlanKind plan)
        {
            switch (plan)
            {
                case LicensePlanKind.Monthly: return "Monthly subscription";
                case LicensePlanKind.Yearly: return "Yearly subscription";
                case LicensePlanKind.Lifetime: return "Lifetime license";
                default: return "Licensed";
            }
        }

        private static TrialSnapshot EvaluateTrial(DateTime firstRunUtc, DateTime lastSeenUtc, DateTime nowUtc)
        {
            var effectiveNow = nowUtc > lastSeenUtc ? nowUtc : lastSeenUtc;
            var remaining = firstRunUtc + TrialLength - effectiveNow;
            if (remaining <= TimeSpan.Zero)
            {
                return new TrialSnapshot(false, 0);
            }

            return new TrialSnapshot(true, Math.Max(1, (int)Math.Ceiling(remaining.TotalDays)));
        }

        private static LicenseData LoadData(ref string warning)
        {
            var path = LicensePath;
            var backup = BackupPath;
            LicenseData data;
            if (TryReadData(path, out data))
            {
                return data;
            }

            if (TryReadData(backup, out data))
            {
                PreserveCorruptFile(path);
                try { File.Copy(backup, path, true); } catch { }
                warning = "The local license state was recovered from backup.";
                return data;
            }

            if (File.Exists(path) || File.Exists(backup))
            {
                PreserveCorruptFile(path);
                PreserveCorruptFile(backup);
                warning = "The local license state was damaged. Contact support if activation reaches its device limit.";
            }

            return null;
        }

        private static bool TryPersistLocked()
        {
            _data.FirstRunUtc = FormatUtc(_firstRunUtc);
            _data.LastSeenUtc = FormatUtc(_lastSeenUtc);
            if (!TryWriteData(_data))
            {
                return false;
            }

            return WriteRegistryTimes(RegistryPath, _firstRunUtc, _lastSeenUtc);
        }

        private static bool TryWriteCandidateLocked(LicenseData candidate)
        {
            return WriteRegistryTimes(RegistryPath, _firstRunUtc, _lastSeenUtc) &&
                   TryWriteData(candidate);
        }

        private static bool TryWriteData(LicenseData data)
        {
            try
            {
                WriteData(LicensePath, BackupPath, data);
                return true;
            }
            catch (Exception ex) when (
                ex is IOException ||
                ex is UnauthorizedAccessException ||
                ex is SerializationException ||
                ex is CryptographicException)
            {
                DebugLog.WriteException("License state save failed", ex);
                return false;
            }
        }

        private static void WriteData(string path, string backupPath, LicenseData data)
        {
            var directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            var temporaryPath = path + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(LicenseData));
                using (var stream = File.Create(temporaryPath))
                {
                    serializer.WriteObject(stream, data);
                    stream.Flush(true);
                }

                if (File.Exists(path))
                {
                    File.Replace(temporaryPath, path, backupPath);
                }
                else
                {
                    File.Move(temporaryPath, path);
                }
            }
            finally
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
        }

        private static bool TryReadData(string path, out LicenseData data)
        {
            data = null;
            if (!File.Exists(path))
            {
                return false;
            }

            try
            {
                if (new FileInfo(path).Length > MaxStateBytes)
                {
                    return false;
                }

                var serializer = new DataContractJsonSerializer(typeof(LicenseData));
                using (var stream = File.OpenRead(path))
                {
                    data = serializer.ReadObject(stream) as LicenseData;
                }

                return data != null && data.SchemaVersion >= 1 && data.SchemaVersion <= SchemaVersion;
            }
            catch (Exception ex) when (
                ex is IOException ||
                ex is UnauthorizedAccessException ||
                ex is SerializationException)
            {
                DebugLog.WriteException("License state read failed", ex);
                return false;
            }
        }

        private static bool TryUnprotect(string protectedValue, out string clearValue)
        {
            clearValue = null;
            try
            {
                var bytes = ProtectedData.Unprotect(
                    Convert.FromBase64String(protectedValue),
                    ProtectionEntropy,
                    DataProtectionScope.CurrentUser);
                clearValue = Encoding.UTF8.GetString(bytes);
                return !string.IsNullOrWhiteSpace(clearValue);
            }
            catch (Exception ex) when (ex is FormatException || ex is CryptographicException)
            {
                return false;
            }
        }

        private static void ReadRegistryTimes(out DateTime firstRunUtc, out DateTime lastSeenUtc)
        {
            firstRunUtc = DateTime.MinValue;
            lastSeenUtc = DateTime.MinValue;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RegistryPath, false))
                {
                    if (key == null)
                    {
                        return;
                    }

                    TryParseUtc(key.GetValue(FirstRunValueName) as string, out firstRunUtc);
                    TryParseUtc(key.GetValue(LastSeenValueName) as string, out lastSeenUtc);
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is System.Security.SecurityException)
            {
                DebugLog.WriteException("License registry read failed", ex);
            }
        }

        private static bool WriteRegistryTimes(string registryPath, DateTime firstRunUtc, DateTime lastSeenUtc)
        {
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(registryPath))
                {
                    if (key == null)
                    {
                        return false;
                    }

                    key.SetValue(FirstRunValueName, FormatUtc(firstRunUtc), RegistryValueKind.String);
                    key.SetValue(LastSeenValueName, FormatUtc(lastSeenUtc), RegistryValueKind.String);
                    return true;
                }
            }
            catch (Exception ex) when (
                ex is IOException ||
                ex is UnauthorizedAccessException ||
                ex is System.Security.SecurityException)
            {
                DebugLog.WriteException("License registry write failed", ex);
                return false;
            }
        }

        private static DateTime Earliest(DateTime first, DateTime second, DateTime fallback)
        {
            if (first == DateTime.MinValue) return second == DateTime.MinValue ? fallback : second;
            if (second == DateTime.MinValue) return first;
            return first < second ? first : second;
        }

        private static DateTime Latest(DateTime first, DateTime second, DateTime fallback)
        {
            var result = first > second ? first : second;
            return result > fallback ? result : fallback;
        }

        private static bool TryParseUtc(string value, out DateTime result)
        {
            if (!DateTime.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out result))
            {
                return false;
            }

            result = result.ToUniversalTime();
            return true;
        }

        private static string FormatUtc(DateTime value)
        {
            return value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);
        }

        private static void PreserveCorruptFile(string path)
        {
            if (!File.Exists(path))
            {
                return;
            }

            try
            {
                File.Move(path, path + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture));
            }
            catch
            {
            }
        }

        private static void EnsureInitialized()
        {
            if (!_initialized)
            {
                throw new InvalidOperationException("License state is not initialized.");
            }
        }

        private static void RaiseChanged()
        {
            Changed?.Invoke(null, EventArgs.Empty);
        }

        private static string LicensePath => Path.Combine(AppPaths.LocalRoot(), "license.json");

        private static string BackupPath => LicensePath + ".bak";

        private sealed class TrialSnapshot
        {
            public TrialSnapshot(bool isActive, int daysRemaining)
            {
                IsActive = isActive;
                DaysRemaining = daysRemaining;
            }

            public bool IsActive { get; }

            public int DaysRemaining { get; }
        }

        private sealed class LicenseSnapshot
        {
            public LicenseSnapshot(
                LicenseStatus status,
                bool isAllowed,
                bool isTrialActive,
                int trialDaysRemaining)
            {
                Status = status;
                IsAllowed = isAllowed;
                IsTrialActive = isTrialActive;
                TrialDaysRemaining = trialDaysRemaining;
            }

            public LicenseStatus Status { get; }

            public bool IsAllowed { get; }

            public bool IsTrialActive { get; }

            public int TrialDaysRemaining { get; }
        }

        [DataContract]
        private sealed class LicenseData
        {
            [DataMember(Name = "schemaVersion")]
            public int SchemaVersion { get; set; }

            [DataMember(Name = "licenseKey", EmitDefaultValue = false)]
            public string ProtectedLicenseKey { get; set; }

            [DataMember(Name = "instanceId", EmitDefaultValue = false)]
            public string InstanceId { get; set; }

            [DataMember(Name = "installId")]
            public string InstallId { get; set; }

            [DataMember(Name = "firstRunUtc")]
            public string FirstRunUtc { get; set; }

            [DataMember(Name = "lastSeenUtc")]
            public string LastSeenUtc { get; set; }

            [DataMember(Name = "trialExpiryNotified")]
            public bool TrialExpiryNotified { get; set; }

            [DataMember(Name = "planKind", EmitDefaultValue = false)]
            public string PlanKind { get; set; }

            [DataMember(Name = "variantId", EmitDefaultValue = false)]
            public long VariantId { get; set; }

            [DataMember(Name = "lastValidatedUtc", EmitDefaultValue = false)]
            public string LastValidatedUtc { get; set; }

            [DataMember(Name = "lastValidationAttemptUtc", EmitDefaultValue = false)]
            public string LastValidationAttemptUtc { get; set; }

            [DataMember(Name = "entitlementInvalid", EmitDefaultValue = false)]
            public bool EntitlementInvalid { get; set; }

            [DataMember(Name = "validationWarningNotified", EmitDefaultValue = false)]
            public bool ValidationWarningNotified { get; set; }

            public LicenseData Clone()
            {
                return new LicenseData
                {
                    SchemaVersion = SchemaVersion,
                    ProtectedLicenseKey = ProtectedLicenseKey,
                    InstanceId = InstanceId,
                    InstallId = InstallId,
                    FirstRunUtc = FirstRunUtc,
                    LastSeenUtc = LastSeenUtc,
                    TrialExpiryNotified = TrialExpiryNotified,
                    PlanKind = PlanKind,
                    VariantId = VariantId,
                    LastValidatedUtc = LastValidatedUtc,
                    LastValidationAttemptUtc = LastValidationAttemptUtc,
                    EntitlementInvalid = EntitlementInvalid,
                    ValidationWarningNotified = ValidationWarningNotified
                };
            }
        }
    }
}
