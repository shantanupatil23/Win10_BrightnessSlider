using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Win10_BrightnessSlider
{
    public static class TailscaleNetworkHelper
    {
        /// <summary>
        /// Returns true if the IPv4 address lies within Tailscale's CGNAT range 100.64.0.0/10.
        /// </summary>
        public static bool IsTailscaleIpv4(IPAddress address)
        {
            if (address == null || address.AddressFamily != AddressFamily.InterNetwork)
                return false;

            var bytes = address.GetAddressBytes();
            return bytes.Length == 4 && bytes[0] == 100 && (bytes[1] & 0xC0) == 0x40;
        }

        public static List<IPAddress> GetLocalTailscaleIpv4Addresses()
        {
            var results = new List<IPAddress>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up)
                        continue;

                    IPInterfaceProperties ipProps;
                    try
                    {
                        ipProps = ni.GetIPProperties();
                    }
                    catch
                    {
                        continue;
                    }

                    foreach (var unicast in ipProps.UnicastAddresses)
                    {
                        if (IsTailscaleIpv4(unicast.Address) && !results.Contains(unicast.Address))
                        {
                            results.Add(unicast.Address);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                RamLogger.Log("[AutoBrightness] Failed to enumerate Tailscale interfaces: " + ex.Message);
            }
            return results;
        }

        public static List<IPAddress> ResolveBindAddresses(string bindMode, IEnumerable<IPAddress> detectedTailscaleAddresses = null)
        {
            if (!string.IsNullOrWhiteSpace(bindMode))
            {
                if (bindMode.Equals(AutoBrightnessSettings.BindModeLocalhostOnly, StringComparison.OrdinalIgnoreCase))
                {
                    return new List<IPAddress> { IPAddress.Loopback };
                }
                if (bindMode.Equals(AutoBrightnessSettings.BindModeAllInterfaces, StringComparison.OrdinalIgnoreCase))
                {
                    return new List<IPAddress> { IPAddress.Any };
                }
            }

            var list = new List<IPAddress> { IPAddress.Loopback };
            var tsAddresses = detectedTailscaleAddresses != null
                ? detectedTailscaleAddresses.Where(IsTailscaleIpv4)
                : GetLocalTailscaleIpv4Addresses();

            foreach (var ip in tsAddresses)
            {
                if (!list.Contains(ip))
                    list.Add(ip);
            }
            return list;
        }
    }
}
