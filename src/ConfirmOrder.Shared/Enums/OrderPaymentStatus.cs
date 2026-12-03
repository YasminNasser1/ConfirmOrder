namespace ConfirmOrder.Shared.Enums;

public enum OrderPaymentStatus
{
    CashOnDelivery = 1,
    PrepaidOfferSent = 2,
    PaidOnline = 3,
    PaymentFailed = 4
}

public enum PaymentMethodType
{
    ApplePay = 1,
    VisaMastercard = 2,
    MobileWallet = 3
}
