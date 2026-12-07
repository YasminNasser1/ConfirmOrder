namespace ConfirmOrder.Shared.Constants;

public static class AuthClaimTypes
{
    public const string TenantId = "tenant_id";
    public const string FullName = "full_name";
}

public static class ErrorCodes
{
    public const string TenantRequired = "TENANT_REQUIRED";
    public const string TenantInactive = "TENANT_INACTIVE";
    public const string UserInactive = "USER_INACTIVE";
    public const string NotFound = "NOT_FOUND";
    public const string OrderNotFound = "ORDER_NOT_FOUND";
    public const string IntegrationNotFound = "INTEGRATION_NOT_FOUND";
    public const string NoActiveIntegration = "NO_ACTIVE_INTEGRATION";
    public const string EmailExists = "EMAIL_EXISTS";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string QuotaExceeded = "QUOTA_EXCEEDED";
    public const string UnsupportedPlatform = "UNSUPPORTED_PLATFORM";
    public const string InvalidPayload = "INVALID_PAYLOAD";
    public const string InvalidJson = "INVALID_JSON";
    public const string MissingPhone = "MISSING_PHONE";
    public const string EmptyMessage = "EMPTY_MESSAGE";
    public const string UnknownAction = "UNKNOWN_ACTION";
    public const string MetaNotConfigured = "META_NOT_CONFIGURED";
    public const string MetaTokenError = "META_TOKEN_ERROR";
    public const string MetaTokenEmpty = "META_TOKEN_EMPTY";
    public const string MetaApiError = "META_API_ERROR";
    public const string WhatsAppNotConfigured = "WHATSAPP_NOT_CONFIGURED";
    public const string BaileysApiError = "BAILEYS_API_ERROR";
    public const string BaileysUnreachable = "BAILEYS_UNREACHABLE";
    public const string GatewayOffline = "GATEWAY_OFFLINE";
    public const string FeatureNotInBundle = "FEATURE_NOT_IN_BUNDLE";
    public const string FeatureDisabled = "FEATURE_DISABLED";
    public const string OrderAlreadyPaid = "ORDER_ALREADY_PAID";
    public const string VoiceCallFailed = "VOICE_CALL_FAILED";
}

public static class DomainDefaults
{
    public const string DefaultCurrency = "ج.م";
    public const string DefaultCustomerName = "عميلنا العزيز";
    public const string DefaultProductName = "منتج";
    public const string DefaultTenantKey = "default";
    public const int DefaultTrialQuota = 100;
    public const int DefaultTrialDays = 14;
    public const int CancellationStateExpiryHours = 24;
    public const decimal DefaultMessageCostEgp = 1.00m;
    public const decimal DefaultPrepaidDiscountPercent = 5.0m;
    public const int DefaultVoiceFallbackDelayMinutes = 30;
    public const int VoiceCallCreditCost = 2;
}
