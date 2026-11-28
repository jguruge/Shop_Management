namespace ShopManagement.Api.Domain;

public enum AttributeDataType { Text, Number, Decimal, Boolean, Date, Select, MultiSelect }

public enum BrandKind { Genuine, Aftermarket, Lubricant, Other }

public enum ProductStatus { Draft, Active, Inactive }

public enum PartNumberKind { Oem, Alternative }

public enum StockMovementType { OpeningBalance, Purchase, Sale, SalesReturn, PurchaseReturn, Adjustment, SaleVoid }

public enum AdjustmentReason { CountCorrection, Damaged, Expired, Lost, Found, InternalUse }

public enum PurchaseInvoiceStatus { Draft, Posted, Cancelled }

public enum InvoiceSource { Manual, Ocr }

public enum PurchasePaymentType { Credit, Cash }

public enum OcrStatus { Pending, Processing, Done, Failed }

public enum PaymentMethod { Cash, Card, BankTransfer, Cheque }

public enum CustomerType { WalkIn, Regular, Garage, Fleet, ThreeWheeler }

public enum CustomerStatus { Active, Blocked }

public enum PriceLevel { Retail, Garage }

public enum SaleStatus { Completed, Voided, PartiallyReturned, Returned }

public enum CreditStatus { Unpaid, PartiallyPaid, Paid, WrittenOff }

public enum RecordStatus { Active, Reversed }

public enum ReminderChannel { Sms, WhatsApp, Email }

public enum CashMovementType { In, Out }
