namespace Core.Entities.Concrete;

public class DeviceInformation
{
    public string DeviceName { get; set; }
    public string DeviceModelName { get; set; }
    public string DeviceBrand { get; set; }
    public string DeviceManufacturer { get; set; }
    public string DeviceType { get; set; } 
    public string OsName { get; set; }
    public string OsVersion { get; set; } 
    public string AppVersion { get; set; }
    public string AppBuildNumber { get; set; }
}