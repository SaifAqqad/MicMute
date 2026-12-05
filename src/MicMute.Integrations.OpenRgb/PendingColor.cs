using MicMute.Core.Diagnostics;
using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;

namespace MicMute.Integrations.OpenRgb;

internal sealed record PendingColor(string Color, string? Filter);