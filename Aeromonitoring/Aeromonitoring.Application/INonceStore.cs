namespace Aeromonitoring.Application;

public interface INonceStore
{
    bool TryUse(string nonce);
}