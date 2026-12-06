namespace RaceServer;

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using MqttService;
using MqttService.Abstraction;

using RaceServer.Abstraction;
using RaceServer.Models;

public class MappingService : MqttService, IMappingService
{
    private readonly ILogger<MappingService>       _logger;
    private readonly IOptionsMonitor<RobotMapping> _optionsMapping;

    public event EventHandler<(string, string)>? PublishMessage;

    private readonly Lock _lock = new();

    // from (virtual device) => to (real device)
    private readonly Dictionary<string, string> _mapping = new();

    // to (real device) => from (virtual device)
    private readonly Dictionary<string, string> _reverseMapping = new();

    private readonly ConcurrentDictionary<string, DateTime> _devicesSeen = new();

    public MappingService(ILogger<MappingService> logger, IOptionsMonitor<RobotMapping> optionsMapping)
    {
        _logger         = logger;
        _optionsMapping = optionsMapping;

        LoadMapping();

        AddSubscribeToStatAndCmd();
        SubscribeTo.Add(MqttConst.TOPIC_DISCOVERY + "/#");

        optionsMapping.OnChange((_, _) => LoadMapping());
    }

    private void LoadMapping()
    {
        _logger.LogInformation("Read new mapping configuration");

        var mapping = _optionsMapping.CurrentValue.Map ?? [];

        lock (_lock)
        {
            _mapping.Clear();
            _reverseMapping.Clear();

            foreach (var m in mapping.Where(m => m.Count >= 2))
            {
                SetMappingUnlocked(m[0], m[1]);
            }
        }
    }

    public IEnumerable<(string from, string to)> GetMapping()
    {
        lock (_lock)
        {
            return _mapping.Select(m => (m.Key, m.Value)).ToList();
        }
    }

    public void UpdateMapping(string from, string to)
    {
        _logger.LogInformation("Update Mapping: \"{From}\" => \"{To}\"", from, to);

        bool isNew;
        lock (_lock)
        {
            isNew = !_mapping.ContainsKey(from);
            SetMappingUnlocked(from, to);
        }

        if (isNew)
        {
            PublishDiscovery(from);
        }
    }

    public void RemoveMapping(string from)
    {
        _logger.LogInformation("Remove Mapping: \"{From}\"", from);

        lock (_lock)
        {
            RemoveMappingUnlocked(from);
        }
    }

    public void ResetMapping()
    {
        LoadMapping();

        foreach (var (from, _) in GetMapping())
        {
            PublishDiscovery(from);
        }
    }

    public IEnumerable<DeviceInfo> GetDevices()
    {
        HashSet<string> virtualNames;
        lock (_lock)
        {
            virtualNames = _mapping.Keys.ToHashSet();
        }

        return _devicesSeen
            .Select(d => new DeviceInfo(d.Key, d.Value, virtualNames.Contains(d.Key)))
            .OrderBy(d => d.Name)
            .ToList();
    }

    /// <summary>
    /// A mapping is 1:1: a virtual device maps to exactly one real device and a real device is
    /// the target of at most one virtual device. Existing mappings that conflict are removed.
    /// </summary>
    private void SetMappingUnlocked(string from, string to)
    {
        // "to" is already the target of another virtual device
        if (_reverseMapping.TryGetValue(to, out var oldFrom))
        {
            RemoveMappingUnlocked(oldFrom);
        }

        // "from" was mapped to another device
        RemoveMappingUnlocked(from);

        // "to" was used as virtual device itself (avoid chained forwarding)
        RemoveMappingUnlocked(to);

        _mapping[from]      = to;
        _reverseMapping[to] = from;
    }

    private void RemoveMappingUnlocked(string from)
    {
        if (_mapping.Remove(from, out var to))
        {
            _reverseMapping.Remove(to);
        }
    }

    private void PublishDiscovery(string name)
    {
        PublishMessage?.Invoke(this, ($"{MqttConst.TOPIC_DISCOVERY}/{name}/config", "virtual"));
    }

    public async Task InitAsync()
    {
        await Task.CompletedTask;

        foreach (var (from, _) in GetMapping())
        {
            PublishDiscovery(from);
        }
    }

    public async Task OnMessageReceived(string topic, string payload)
    {
        await Task.CompletedTask;

        var discoveryInfo = AnalyseTopic(MqttConst.TOPIC_DISCOVERY, topic);
        if (discoveryInfo is not null)
        {
            _devicesSeen[discoveryInfo.Value.name] = DateTime.UtcNow;
            return;
        }

        var fromInfo = AnalyseTopic(MqttConst.TOPIC_CMND, topic);

        if (fromInfo is not null)
        {
            _devicesSeen[fromInfo.Value.name] = DateTime.UtcNow;

            string? toName;
            lock (_lock)
            {
                _mapping.TryGetValue(fromInfo.Value.name, out toName);
            }

            if (toName is not null)
            {
                // forward message
                var forwardTopic = $"{MqttConst.TOPIC_CMND}/{toName}/{fromInfo.Value.tag}";
                PublishMessage?.Invoke(this, (forwardTopic, payload));
                _logger.LogInformation($"MappingService(OnMessageReceived): Map-Forward {topic} => {forwardTopic}");
            }
        }

        fromInfo = AnalyseTopic(MqttConst.TOPIC_STAT, topic);

        if (fromInfo is not null)
        {
            _devicesSeen[fromInfo.Value.name] = DateTime.UtcNow;

            string? toName;
            lock (_lock)
            {
                _reverseMapping.TryGetValue(fromInfo.Value.name, out toName);
            }

            if (toName is not null)
            {
                // forward message
                var forwardTopic = $"{MqttConst.TOPIC_STAT}/{toName}/{fromInfo.Value.tag}";
                PublishMessage?.Invoke(this, (forwardTopic, payload));
                _logger.LogInformation($"MappingService(OnMessageReceived): Map-Reverse {topic} => {forwardTopic}");
            }
        }
    }
}
