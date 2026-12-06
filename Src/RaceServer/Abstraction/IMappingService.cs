namespace RaceServer.Abstraction;

using System.Collections.Generic;

using MqttService.Abstraction;

using RaceServer.Models;

public interface IMappingService : IMqttService
{
    IEnumerable<(string from, string to)> GetMapping();

    void UpdateMapping(string from, string to);
    void RemoveMapping(string from);

    /// <summary>Discard all runtime changes and reload the mapping from the configuration (appsettings.json).</summary>
    void ResetMapping();

    /// <summary>Devices seen on MQTT (stat, cmnd and discovery topics).</summary>
    IEnumerable<DeviceInfo> GetDevices();
}
