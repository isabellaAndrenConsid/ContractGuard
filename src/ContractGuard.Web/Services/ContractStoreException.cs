namespace ContractGuard.Web.Services;

/// <summary>Saved contracts could not be read or written. The message is suitable for users.</summary>
public sealed class ContractStoreException(string message, Exception? innerException = null)
    : Exception(message, innerException);
