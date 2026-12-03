using Tmds.DBus.Protocol;

namespace MicMute.Platform.Linux.DBus;

/// <summary>Small helpers around Tmds.DBus.Protocol's low-level API.</summary>
/// <summary>Writes a message body. MessageWriter is a mutable ref struct, so it must be passed by ref.</summary>
internal delegate void BodyWriter(ref MessageWriter writer);
