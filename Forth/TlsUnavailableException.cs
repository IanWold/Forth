namespace Forth;

internal class TlsUnavailableException() : Exception("Requires OpenSSL's libssl for HTTPS, which isn't installed.");
