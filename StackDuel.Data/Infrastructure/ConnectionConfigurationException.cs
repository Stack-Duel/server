namespace StackDuel.Data.Infrastructure;

internal sealed class ConnectionConfigurationException(string message, Exception? innerException = null)
    : Exception(message, innerException);