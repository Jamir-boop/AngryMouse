using rattlepop.Util;
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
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
            LicensePlanKind planKind = LicensePlanKind.Unknown)
        {
            Status = status;
            Message = message ?? string.Empty;
            InstanceId = instanceId;
            PlanKind = planKind;
        }

        public LicenseOperationStatus Status { get; }

        public string Message { get; }

        public string InstanceId { get; }

        public LicensePlanKind PlanKind { get; }

        public bool IsSuccess => Status == LicenseOperationStatus.Success;
    }

    internal static class LicenseService
    {
        // rattlepop license server (license-server/SPEC.md, "App API").
        private const string BaseUrl = "https://license.rattlepop.click/v1/";
        private const int MaxResponseBytes = 64 * 1024;

        private static readonly HttpClient Client = CreateClient();

        public static bool IsConfigured =>
            !string.IsNullOrWhiteSpace(BaseUrl) &&
            BaseUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

        public static async Task<LicenseOperationResult> ActivateAsync(string licenseKey, string installId)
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
                "activate",
                new ServiceRequest
                {
                    LicenseKey = licenseKey.Trim(),
                    InstallId = installId
                }).ConfigureAwait(false);

            if (!response.Result.IsSuccess)
            {
                if (response.Result.Status == LicenseOperationStatus.Invalid && response.Body.Error == "not_found")
                {
                    return new LicenseOperationResult(
                        LicenseOperationStatus.Invalid,
                        "Key not found. If you bought in the last few minutes, wait a minute and try again.");
                }

                return response.Result;
            }

            var body = response.Body;
            var planKind = ParsePlan(body.Plan);
            if (!IsValidInstanceId(body.InstanceId) ||
                !IsActive(body.Status) ||
                planKind == LicensePlanKind.Unknown)
            {
                return InvalidResponse();
            }

            return new LicenseOperationResult(
                LicenseOperationStatus.Success,
                "rattlepop is activated.",
                body.InstanceId,
                planKind);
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
                "validate",
                new ServiceRequest
                {
                    LicenseKey = licenseKey,
                    InstanceId = instanceId
                }).ConfigureAwait(false);

            if (!response.Result.IsSuccess)
            {
                return ValidateFailure(response);
            }

            var body = response.Body;
            var planKind = ParsePlan(body.Plan);
            if (!IsActive(body.Status) ||
                planKind == LicensePlanKind.Unknown ||
                !string.Equals(body.InstanceId, instanceId, StringComparison.OrdinalIgnoreCase))
            {
                return InvalidResponse();
            }

            return new LicenseOperationResult(
                LicenseOperationStatus.Success,
                "License validated.",
                instanceId,
                planKind);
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
                "deactivate",
                new ServiceRequest
                {
                    LicenseKey = licenseKey,
                    InstanceId = instanceId
                }).ConfigureAwait(false);

            // An unknown key has no activation to release, so the local state can be cleared.
            if (response.Result.Status == LicenseOperationStatus.Invalid && response.Body.Error == "not_found")
            {
                return new LicenseOperationResult(LicenseOperationStatus.Success, "License already deactivated.");
            }

            if (!response.Result.IsSuccess)
            {
                return response.Result;
            }

            if (response.Body.Deactivated == true)
            {
                return new LicenseOperationResult(LicenseOperationStatus.Success, "License deactivated.");
            }

            return InvalidResponse();
        }

        [Conditional("DEBUG")]
        public static void RunDebugSelfCheck()
        {
            var body = Deserialize("{\"instance_id\":\"instance-1\",\"plan\":\"monthly\",\"status\":\"active\"}");
            if (body.InstanceId != "instance-1" ||
                !IsActive(body.Status) ||
                ParsePlan(body.Plan) != LicensePlanKind.Monthly)
            {
                throw new InvalidOperationException("License service self-check failed: activation response.");
            }

            if (ParsePlan("yearly") != LicensePlanKind.Yearly ||
                ParsePlan("lifetime") != LicensePlanKind.Lifetime ||
                ParsePlan("Lifetime") != LicensePlanKind.Unknown ||
                ParsePlan("unknown") != LicensePlanKind.Unknown ||
                ParsePlan(null) != LicensePlanKind.Unknown)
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

            const string edgeHtml = "<!DOCTYPE html><html><body>404 Not Found</body></html>";
            if (ClassifyFailure(HttpStatusCode.NotFound, "{\"error\":\"not_found\"}") != LicenseOperationStatus.Invalid ||
                ClassifyFailure(HttpStatusCode.Forbidden, "{\"error\":\"inactive\"}") != LicenseOperationStatus.Invalid ||
                ClassifyFailure(HttpStatusCode.BadRequest, "{\"error\":\"bad_request\"}") != LicenseOperationStatus.Invalid ||
                ClassifyFailure(HttpStatusCode.NotFound, edgeHtml) != LicenseOperationStatus.Unavailable ||
                ClassifyFailure(HttpStatusCode.Forbidden, edgeHtml) != LicenseOperationStatus.Unavailable ||
                ClassifyFailure(HttpStatusCode.NotFound, null) != LicenseOperationStatus.Unavailable ||
                ClassifyFailure(HttpStatusCode.NotFound, "{\"error\":\"inactive\"}") != LicenseOperationStatus.Unavailable ||
                ClassifyFailure(HttpStatusCode.NotFound, "{\"error\":\"other\"}") != LicenseOperationStatus.Unavailable ||
                ClassifyFailure((HttpStatusCode)409, "{\"error\":\"device_limit\"}") != LicenseOperationStatus.Error ||
                ClassifyFailure((HttpStatusCode)409, edgeHtml) != LicenseOperationStatus.Unavailable ||
                ClassifyFailure((HttpStatusCode)429, "{\"error\":\"rate_limited\"}") != LicenseOperationStatus.Unavailable ||
                ClassifyFailure(HttpStatusCode.InternalServerError, "{\"error\":\"server_error\"}") != LicenseOperationStatus.Unavailable ||
                ClassifyFailure(HttpStatusCode.BadGateway, edgeHtml) != LicenseOperationStatus.Unavailable ||
                ClassifyFailure(HttpStatusCode.Found, null) != LicenseOperationStatus.Unavailable)
            {
                throw new InvalidOperationException("License service self-check failed: HTTP classification.");
            }

            Func<LicenseOperationStatus, string, LicenseOperationStatus> validate = (status, error) =>
                ValidateFailure(new ServiceResponse(
                    new LicenseOperationResult(status, string.Empty),
                    new ServiceBody { Error = error })).Status;
            if (validate(LicenseOperationStatus.Invalid, "inactive") != LicenseOperationStatus.Invalid ||
                validate(LicenseOperationStatus.Invalid, "not_found") != LicenseOperationStatus.Unavailable ||
                validate(LicenseOperationStatus.Invalid, "bad_request") != LicenseOperationStatus.Unavailable ||
                validate(LicenseOperationStatus.Unavailable, null) != LicenseOperationStatus.Unavailable ||
                validate(LicenseOperationStatus.Error, "device_limit") != LicenseOperationStatus.Error)
            {
                throw new InvalidOperationException("License service self-check failed: validate classification.");
            }

            var request = Encoding.UTF8.GetString(Serialize(new ServiceRequest { LicenseKey = "KEY", InstallId = "install-1" }));
            if (request != "{\"install_id\":\"install-1\",\"license_key\":\"KEY\"}")
            {
                throw new InvalidOperationException("License service self-check failed: request body.");
            }
        }

        private static async Task<ServiceResponse> SendAsync(string endpoint, ServiceRequest fields)
        {
            using (var timeout = new CancellationTokenSource(Client.Timeout))
            {
                try
                {
                    using (var request = new HttpRequestMessage(HttpMethod.Post, BaseUrl + endpoint))
                    using (var content = new ByteArrayContent(Serialize(fields)))
                    {
                        request.Headers.Accept.ParseAdd("application/json");
                        content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
                        request.Content = content;
                        using (var response = await Client.SendAsync(
                            request,
                            HttpCompletionOption.ResponseHeadersRead,
                            timeout.Token).ConfigureAwait(false))
                        using (timeout.Token.Register(response.Dispose))
                        {
                            if (!response.IsSuccessStatusCode)
                            {
                                string errorText = null;
                                try
                                {
                                    errorText = await ReadTextAsync(response, timeout.Token).ConfigureAwait(false);
                                }
                                catch (Exception ex) when (!timeout.IsCancellationRequested && (ex is IOException || ex is InvalidDataException))
                                {
                                    DebugLog.WriteException("License error response could not be read", ex);
                                }

                                var status = ClassifyFailure(response.StatusCode, errorText);
                                var errorBody = status == LicenseOperationStatus.Unavailable ? new ServiceBody() : Deserialize(errorText);
                                return new ServiceResponse(
                                    new LicenseOperationResult(status, FailureMessage(status, errorBody.Error)),
                                    errorBody);
                            }

                            var body = Deserialize(await ReadTextAsync(response, timeout.Token).ConfigureAwait(false));
                            return new ServiceResponse(
                                new LicenseOperationResult(LicenseOperationStatus.Success, string.Empty),
                                body);
                        }
                    }
                }
                catch (Exception ex) when (ex is OperationCanceledException || timeout.IsCancellationRequested)
                {
                    return new ServiceResponse(
                        new LicenseOperationResult(LicenseOperationStatus.Unavailable, "The licensing service timed out."),
                        new ServiceBody());
                }
                catch (HttpRequestException)
                {
                    return new ServiceResponse(
                        new LicenseOperationResult(LicenseOperationStatus.Unavailable, "The licensing service is unavailable."),
                        new ServiceBody());
                }
                catch (Exception ex) when (
                    ex is IOException ||
                    ex is SerializationException ||
                    ex is InvalidDataException)
                {
                    return new ServiceResponse(InvalidResponse(), new ServiceBody());
                }
            }
        }

        // On validate only a revoked license is definitive; a missing key or bad request may be a server fault
        // that must not lock every paid user at once, so the offline window applies.
        private static LicenseOperationResult ValidateFailure(ServiceResponse response)
        {
            if (response.Result.Status == LicenseOperationStatus.Invalid && response.Body.Error != "inactive")
            {
                return new LicenseOperationResult(LicenseOperationStatus.Unavailable, FailureMessage(LicenseOperationStatus.Unavailable, null));
            }

            return response.Result;
        }

        // Only our own JSON error codes are definitive; edge pages, rate limits, and 5xx answers are outages.
        private static LicenseOperationStatus ClassifyFailure(HttpStatusCode statusCode, string bodyText)
        {
            ServiceBody body;
            try
            {
                body = Deserialize(bodyText);
            }
            catch (InvalidDataException)
            {
                return LicenseOperationStatus.Unavailable;
            }

            var code = (int)statusCode;
            if ((code == 400 && body.Error == "bad_request") ||
                (code == 403 && body.Error == "inactive") ||
                (code == 404 && body.Error == "not_found"))
            {
                return LicenseOperationStatus.Invalid;
            }

            if (code == 409 && body.Error == "device_limit")
            {
                return LicenseOperationStatus.Error;
            }

            return LicenseOperationStatus.Unavailable;
        }

        private static string FailureMessage(LicenseOperationStatus status, string errorCode)
        {
            switch (errorCode)
            {
                case "not_found":
                    return "This license key was not found.";
                case "inactive":
                    return "This license is no longer active.";
                case "bad_request":
                    return "The licensing service rejected the request.";
                case "device_limit":
                    return "This license is already active on 3 devices. Deactivate it on another device, then try again.";
            }

            return status == LicenseOperationStatus.Unavailable
                ? "The licensing service is unavailable."
                : "The licensing service returned an unexpected response.";
        }

        private static async Task<string> ReadTextAsync(HttpResponseMessage response, CancellationToken cancellationToken)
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

                return Encoding.UTF8.GetString(output.ToArray());
            }
        }

        private static ServiceBody Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                throw new InvalidDataException("License response is empty.");
            }

            try
            {
                var serializer = new DataContractJsonSerializer(typeof(ServiceBody));
                using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                {
                    var body = serializer.ReadObject(stream) as ServiceBody;
                    if (body == null)
                    {
                        throw new InvalidDataException("License response is invalid.");
                    }

                    return body;
                }
            }
            catch (SerializationException ex)
            {
                throw new InvalidDataException("License response is invalid.", ex);
            }
        }

        private static byte[] Serialize(ServiceRequest request)
        {
            var serializer = new DataContractJsonSerializer(typeof(ServiceRequest));
            using (var stream = new MemoryStream())
            {
                serializer.WriteObject(stream, request);
                return stream.ToArray();
            }
        }

        private static LicensePlanKind ParsePlan(string plan)
        {
            switch (plan)
            {
                case "monthly": return LicensePlanKind.Monthly;
                case "yearly": return LicensePlanKind.Yearly;
                case "lifetime": return LicensePlanKind.Lifetime;
                default: return LicensePlanKind.Unknown;
            }
        }

        private static bool IsActive(string status)
        {
            return string.Equals(status, "active", StringComparison.Ordinal);
        }

        private static bool IsValidInstanceId(string instanceId)
        {
            return !string.IsNullOrWhiteSpace(instanceId) && instanceId.Length <= 256;
        }

        private static LicenseOperationResult InvalidResponse()
        {
            return new LicenseOperationResult(
                LicenseOperationStatus.Error,
                "The licensing service returned an invalid response.");
        }

        private static LicenseOperationResult Misconfigured()
        {
            return new LicenseOperationResult(
                LicenseOperationStatus.Misconfigured,
                "Online activation is not configured in this build.");
        }

        private static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("rattlepop/" + App.DisplayVersion);
            return client;
        }

        private sealed class ServiceResponse
        {
            public ServiceResponse(LicenseOperationResult result, ServiceBody body)
            {
                Result = result;
                Body = body;
            }

            public LicenseOperationResult Result { get; }

            public ServiceBody Body { get; }
        }

        [DataContract]
        private sealed class ServiceRequest
        {
            [DataMember(Name = "license_key", EmitDefaultValue = false)]
            public string LicenseKey { get; set; }

            [DataMember(Name = "install_id", EmitDefaultValue = false)]
            public string InstallId { get; set; }

            [DataMember(Name = "instance_id", EmitDefaultValue = false)]
            public string InstanceId { get; set; }
        }

        [DataContract]
        private sealed class ServiceBody
        {
            [DataMember(Name = "instance_id")]
            public string InstanceId { get; set; }

            [DataMember(Name = "plan")]
            public string Plan { get; set; }

            [DataMember(Name = "status")]
            public string Status { get; set; }

            [DataMember(Name = "deactivated")]
            public bool? Deactivated { get; set; }

            [DataMember(Name = "error")]
            public string Error { get; set; }
        }
    }
}
