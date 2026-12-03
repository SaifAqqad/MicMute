using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;
using MicMute.Core.Diagnostics;
using MicMute.Core.Platform;

namespace MicMute.Integrations.OpenRgb;

internal sealed record PendingColor(string Color, string? Filter);
