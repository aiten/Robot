namespace RaceServer.Models;

using System;

public record DeviceInfo(string Name, DateTime LastSeen, bool IsVirtual);
