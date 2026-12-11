/** One mapping: commands for the virtual device "from" are forwarded to the real device "to". */
export interface MappingEntry {
  from: string;
  to: string;
}

export interface DeviceInfo {
  name: string;
  lastSeen: string;
  isVirtual: boolean;
}

export interface ServerInfo {
  version: string;
  name: string;
  fullName: string;
  copyright: string;
}
