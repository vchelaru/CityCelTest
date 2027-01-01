using Online;

namespace Rtc;

public interface IRtc : IWire
{
    string? Says { get; }
    void Hears(string answer);
    bool Open { get; }
    string? Ended { get; }
}
