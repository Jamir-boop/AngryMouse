using rattlepop.Util;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace rattlepop.Licensing
{
    internal enum LicenseOperationStatus
    {
        Success,
        Invalid,
        Unavailable,
        Misconfigured,
        Error
    }

    internal enum LicensePlanKind
    {
        Unknown,
        Monthly,
        Yearly,
        Lifetime
    }

    internal sealed class LicenseOperationResult
    {
        public LicenseOperationResult(
            LicenseOperationStatus status,
            string message,
            string instanceId = null,
            LicensePlanKind planKind = LicensePlanKind.Unknown,
            long variantId = 0)
        {
            Status = status;
            Message = message ?? string.Empty;
            InstanceId = instanceId;
            PlanKind = planKind;
            VariantId = variantId;
        }

        public LicenseOperationStatus Status { get; }

        public string Message { get; }

        public string InstanceId { get; }

        public LicensePlanKind PlanKind { get; }

        public long VariantId { get; }

        public bool IsSuccess => Status == LicenseOperationStatus.Success;
    }

    internal static class LicenseService
    {
        // Verified live Lemon Squeezy store, product, and variant IDs.
        private const long ExpectedStoreId = 445857;
        private const long ExpectedProductId = 1284326;
        private const long MonthlyVariantId = 2008208;
        private const long YearlyVariantId = 2008210;
        private const long LifetimeVariantId = 2008206;
        private const int MaxResponseBytes = 64 * 1024;
        private const string ActivateUrl = "https://api.lemonsqueezy.com/v1/licenses/activate";
        private const string ValidateUrl = "https://api.lemonsqueezy.com/v1/licenses/validate";
        private const string DeactivateUrl = "https://api.lemonsqueezy.com/v1/licenses/deactivate";

        private static readonly HttpClient Client = CreateClient();

        public static bool IsConfigured =>
            ExpectedStoreId > 0 && ExpectedProductId > 0 &&
            MonthlyVariantId > 0 && YearlyVariantId > 0 && LifetimeVariantId > 0;

        public static async Task<LicenseOperationResult> ActivateAsync(string licenseKey, string instanceName)
        {
            if (!IsConfigured)
            {
                return Misconfigured();
            }

            if (string.IsNullOrWhiteSpace(licenseKey) || licenseKey.Length > 256)
            {
                return new LicenseOperationResult(LicenseOperationStatus.Invalid, "Enter a valid license key.");
            }

            var response = await SendAsync(
                ActivateUrl,
                new Dictionary<string, string>
                {
                    { "license_key", licenseKey.Trim() },
                    { "instance_name", instanceName }
                }).ConfigureAwait(false);

            if (!response.Result.IsSuccess)
            {
                return response.Result;
            }

            var body = response.Body;
            if (body.Activated != true ||
                body.Instance == null ||
                string.IsNullOrWhiteSpace(body.Instance.Id) ||
                body.Instance.Id.Length > 256)
            {
                return Invalid(body.Error, "The license key could not be activated.");
            }

            LicensePlanKind planKind;
            if (!TryGetPlan(body.Meta, out planKind) || !IsActive(body.LicenseKey))
            {
                await DeactivateAsync(licenseKey.Trim(), body.Instance.Id).ConfigureAwait(false);
                return new LicenseOperationResult(LicenseOperationStatus.Invalid, "This license key is for a different product.");
            }

            return new LicenseOperationResult(
                LicenseOperationStatus.Success,
                "rattlepop is activated.",
                body.Instance.Id,
                planKind,
                body.Meta.VariantId);
        }

        public static async Task<LicenseOperationResult> ValidateAsync(string licenseKey, string instanceId)
        {
            if (!IsConfigured)
            {
                return Misconfigured();
            }

            if (string.IsNullOrWhiteSpace(licenseKey) ||
                licenseKey.Length > 256 ||
                string.IsNullOrWhiteSpace(instanceId) ||
                instanceId.Length > 256)
            {
                return new LicenseOperationResult(LicenseOperationStatus.Invalid, "The local license is incomplete.");
            }

            var response = await SendAsync(
                ValidateUrl,
                new Dictionary<string, string>
                {
                    { "license_key", licenseKey },
                    { "instance_id", instanceId }
                }).ConfigureAwait(false);

            if (!response.Result.IsSuccess)
            {
                return response.Result;
            }

            var body = response.Body;
            if (body.Valid != true)
            {
                return Invalid(body.Error, "This license is no longer valid.");
            }

            LicensePlanKind planKind;
            if (!TryGetPlan(body.Meta, out planKind) ||
                !IsActive(body.LicenseKey) ||
                body.Instance == null ||
                !string.Equals(body.Instance.Id, instanceId, StringComparison.OrdinalIgnoreCase))
            {
                return new LicenseOperationResult(LicenseOperationStatus.Invalid, "The license response did not match this installation.");
            }

            return new LicenseOperationResult(
                LicenseOperationStatus.Success,
                "License validated.",
                instanceId,
                planKind,
                body.Meta.VariantId);
        }

        public static async Task<LicenseOperationResult> DeactivateAsync(string licenseKey, string instanceId)
        {
            if (!IsConfigured)
            {
                return Misconfigured();
            }

            if (string.IsNullOrWhiteSpace(licenseKey) ||
                licenseKey.Length > 256 ||
                string.IsNullOrWhiteSpace(instanceId) ||
                instanceId.Length > 256)
            {
                return new LicenseOperationResult(LicenseOperationStatus.Invalid, "The local license is incomplete.");
            }

            var response = await SendAsync(
                DeactivateUrl,
                new Dictionary<string, string>
                {
                    { "license_key", licenseKey },
                    { "instance_id", instanceId }
                },
                notFoundIsSuccess: true).ConfigureAwait(false);

            if (!response.Result.IsSuccess)
            {
                return response.Result;
            }

            if (response.Body == null || response.Body.Deactivated == true || response.WasNotFound)
            {
                return new LicenseOperationResult(LicenseOperationStatus.Success, "License deactivated.");
            }

            return Invalid(response.Body.Error, "The license could not be deactivated.");
        }

        [Conditional("DEBUG")]
        public static void RunDebugSelfCheck()
        {
            var body = Deserialize(
                "{\"activated\":true,\"license_key\":{\"status\":\"active\"}," +
                "\"instance\":{\"id\":\"instance-1\"}," +
                "\"meta\":{\"store_id\":1,\"product_id\":2,\"variant_id\":3}}");
            if (body.Activated != true ||
                body.Instance == null ||
                body.Instance.Id != "instance-1" ||
                GetPlan(body.Meta, 1, 2, 3, 4, 5) != LicensePlanKind.Monthly)
            {
                throw new InvalidOperationException("License service self-check failed: activation response.");
            }

            if (GetPlan(new ProviderMeta { StoreId = 1, ProductId = 2, VariantId = 4 }, 1, 2, 3, 4, 5) != LicensePlanKind.Yearly ||
                GetPlan(new ProviderMeta { StoreId = 1, ProductId = 2, VariantId = 5 }, 1, 2, 3, 4, 5) != LicensePlanKind.Lifetime ||
                GetPlan(new ProviderMeta { StoreId = 1, ProductId = 2, VariantId = 6 }, 1, 2, 3, 4, 5) != LicensePlanKind.Unknown)
            {
                throw new InvalidOperationException("License service self-check failed: plan mapping.");
            }

            try
            {
                Deserialize("not-json");
                throw new InvalidOperationException("License service self-check failed: malformed response accepted.");
            }
            catch (InvalidDataException)
            {
            }

            if (ClassifyFailureStatus(HttpStatusCode.BadRequest) != LicenseOperationStatus.Invalid ||
                ClassifyFailureStatus(HttpStatusCode.NotFound) != LicenseOperationStatus.Invalid ||
                ClassifyFailureStatus((HttpStatusCode)422) != LicenseOperationStatus.Invalid ||
                ClassifyFailureStatus(HttpStatusCode.RequestTimeout) != LicenseOperationStatus.Unavailable ||
                ClassifyFailureStatus((HttpStatusCode)429) != LicenseOperationStatus.Unavailable ||
                ClassifyFailureStatus(HttpStatusCode.InternalServerError) != LicenseOperationStatus.Unavailable ||
                ClassifyFailureStatus(HttpStatusCode.Found) != LicenseOperationStatus.Error ||
                ClassifyFailureStatus((HttpStatusCode)600) != LicenseOperationStatus.Error)
            {
                throw new InvalidOperationException("License service self-check failed: HTTP classification.");
            }
        }

        private static async Task<ServiceResponse> SendAsync(
            string url,
            IDictionary<string, string> fields,
            bool notFoundIsSuccess = false)
        {
            using (var timeout = new CancellationTokenSource(Client.Timeout))
            {
                try
                {
                    using (var request = new HttpRequestMessage(HttpMethod.Post, url))
                    using (var content = new FormUrlEncodedContent(fields))
                    {
                        request.Headers.Accept.ParseAdd("application/json");
                        request.Content = content;
                        using (var response = await Client.SendAsync(
                            request,
                            HttpCompletionOption.ResponseHeadersRead,
                            timeout.Token).ConfigureAwait(false))
                        using (timeout.Token.Register(response.Dispose))
                        {
                            if (notFoundIsSuccess && response.StatusCode == HttpStatusCode.NotFound)
                            {
                                return new ServiceResponse(
                                    new LicenseOperationResult(LicenseOperationStatus.Success, "License already deactivated."),
                                    null,
                                    true);
                            }

                            if (!response.IsSuccessStatusCode)
                            {
                                var status = ClassifyFailureStatus(response.StatusCode);
                                ProviderResponse errorBody = null;
                                try
                                {
                                    errorBody = await ReadBodyAsync(response, timeout.Token).ConfigureAwait(false);
                                }
                                catch (Exception ex) when (!timeout.IsCancellationRequested && (ex is IOException || ex is SerializationException))
                                {
                                    DebugLog.WriteException("License error response could not be read", ex);
                                }

                                var message = errorBody == null ? null : errorBody.Error;
                                return new ServiceResponse(
                                    new LicenseOperationResult(status, SafeMessage(message, FailureFallback(status))),
                                    errorBody,
                                    false);
                            }

                            var body = await ReadBodyAsync(response, timeout.Token).ConfigureAwait(false);
                            if (body == null)
                            {
                                return new ServiceResponse(
                                    new LicenseOperationResult(LicenseOperationStatus.Error, "The licensing service returned an invalid response."),
                                    null,
                                    false);
                            }

                            return new ServiceResponse(
                                new LicenseOperationResult(LicenseOperationStatus.Success, string.Empty),
                                body,
                                false);
                        }
                    }
                }
                catch (Exception ex) when (ex is OperationCanceledException || timeout.IsCancellationRequested)
                {
                    return new ServiceResponse(
                        new LicenseOperationResult(LicenseOperationStatus.Unavailable, "The licensing service timed out."),
                        null,
                        false);
                }
                catch (HttpRequestException)
                {
                    return new ServiceResponse(
                        new LicenseOperationResult(LicenseOperationStatus.Unavailable, "The licensing service is unavailable."),
                        null,
                        false);
                }
                catch (Exception ex) when (
                    ex is IOException ||
                    ex is SerializationException ||
                    ex is InvalidDataException)
                {
                    return new ServiceResponse(
                        new LicenseOperationResult(LicenseOperationStatus.Error, "The licensing service returned an invalid response."),
                        null,
                        false);
                }
            }
        }

        private static LicenseOperationStatus ClassifyFailureStatus(HttpStatusCode statusCode)
        {
            var code = (int)statusCode;
            if (code == 400 || code == 404 || code == 422)
            {
                return LicenseOperationStatus.Invalid;
            }

            if (code == 408 || code == 429 || (code >= 500 && code <= 599))
            {
                return LicenseOperationStatus.Unavailable;
            }

            return LicenseOperationStatus.Error;
        }

        private static string FailureFallback(LicenseOperationStatus status)
        {
            switch (status)
            {
                case LicenseOperationStatus.Invalid:
                    return "The licensing service rejected the request.";
                case LicenseOperationStatus.Unavailable:
                    return "The licensing service is unavailable.";
                default:
                    return "The licensing service returned an unexpected response.";
            }
        }

        private static async Task<ProviderResponse> ReadBodyAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        {
            if (response.Content == null)
            {
                return null;
            }

            if (response.Content.Headers.ContentLength > MaxResponseBytes)
            {
                throw new InvalidDataException("License response is too large.");
            }

            using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var output = new MemoryStream())
            {
                var buffer = new byte[4096];
                int read;
                while ((read = await input.ReadAsync(buffer, 0, buffer.Length, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    if (output.Length + read > MaxResponseBytes)
                    {
                        throw new InvalidDataException("License response is too large.");
                    }

                    output.Write(buffer, 0, read);
                }

                if (output.Length == 0)
                {
                    return null;
                }

                return Deserialize(Encoding.UTF8.GetString(output.ToArray()));
            }
        }

        private static ProviderResponse Deserialize(string json)
        {
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(ProviderResponse));
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json ?? string.Empty)))
                {
                    return serializer.ReadObject(stream) as ProviderResponse;
                }
            }
            catch (SerializationException ex)
            {
                throw new InvalidDataException("License response is invalid.", ex);
            }
        }

        private static bool TryGetPlan(ProviderMeta meta, out LicensePlanKind planKind)
        {
            planKind = GetPlan(
                meta,
                ExpectedStoreId,
                ExpectedProductId,
                MonthlyVariantId,
                YearlyVariantId,
                LifetimeVariantId);
            return planKind != LicensePlanKind.Unknown;
        }

        private static LicensePlanKind GetPlan(
            ProviderMeta meta,
            long storeId,
            long productId,
            long monthlyVariantId,
            long yearlyVariantId,
            long lifetimeVariantId)
        {
            if (meta == null || meta.StoreId != storeId || meta.ProductId != productId)
            {
                return LicensePlanKind.Unknown;
            }

            if (meta.VariantId == monthlyVariantId) return LicensePlanKind.Monthly;
            if (meta.VariantId == yearlyVariantId) return LicensePlanKind.Yearly;
            if (meta.VariantId == lifetimeVariantId) return LicensePlanKind.Lifetime;
            return LicensePlanKind.Unknown;
        }

        private static bool IsActive(ProviderLicenseKey licenseKey)
        {
            return licenseKey != null &&
                   string.Equals(licenseKey.Status, "active", StringComparison.OrdinalIgnoreCase);
        }

        private static LicenseOperationResult Invalid(string providerMessage, string fallback)
        {
            return new LicenseOperationResult(
                LicenseOperationStatus.Invalid,
                SafeMessage(providerMessage, fallback));
        }

        private static LicenseOperationResult Misconfigured()
        {
            return new LicenseOperationResult(
                LicenseOperationStatus.Misconfigured,
                "Online activation is not configured in this build.");
        }

        private static string SafeMessage(string value, string fallback)
        {
            var message = string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
            message = message.Replace('\r', ' ').Replace('\n', ' ');
            return message.Length <= 200 ? message : message.Substring(0, 197) + "...";
        }

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("rattlepop/" + App.DisplayVersion);
            return client;
        }

        private sealed class ServiceResponse
        {
            public ServiceResponse(
                LicenseOperationResult result,
                ProviderResponse body,
                bool wasNotFound)
            {
                Result = result;
                Body = body;
                WasNotFound = wasNotFound;
            }

            public LicenseOperationResult Result { get; }

            public ProviderResponse Body { get; }

            public bool WasNotFound { get; }
        }

        [DataContract]
        private sealed class ProviderResponse
        {
            [DataMember(Name = "activated")]
            public bool? Activated { get; set; }

            [DataMember(Name = "valid")]
            public bool? Valid { get; set; }

            [DataMember(Name = "deactivated")]
            public bool? Deactivated { get; set; }

            [DataMember(Name = "error")]
            public string Error { get; set; }

            [DataMember(Name = "license_key")]
            public ProviderLicenseKey LicenseKey { get; set; }

            [DataMember(Name = "instance")]
            public ProviderInstance Instance { get; set; }

            [DataMember(Name = "meta")]
            public ProviderMeta Meta { get; set; }
        }

        [DataContract]
        private sealed class ProviderLicenseKey
        {
            [DataMember(Name = "status")]
            public string Status { get; set; }
        }

        [DataContract]
        private sealed class ProviderInstance
        {
            [DataMember(Name = "id")]
            public string Id { get; set; }
        }

        [DataContract]
        private sealed class ProviderMeta
        {
            [DataMember(Name = "store_id")]
            public long StoreId { get; set; }

            [DataMember(Name = "product_id")]
            public long ProductId { get; set; }

            [DataMember(Name = "variant_id")]
            public long VariantId { get; set; }
        }
    }
}
