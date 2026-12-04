using System;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using CSM.API;
using CSM.Util;

namespace CSM.Networking
{
    public static class IpAddress
    {
        public static string GetLocalIpAddress()
        {
            try
            {
                //Create a new socket
                using (Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
                {
                    //Connect to some server to non-listening port
                    socket.Connect(CSM.Settings.ApiServer, 65530);
                    //Get the IP Address (Internal) from the IPEndPoint
                    return socket.LocalEndPoint is IPEndPoint endPoint ? endPoint.Address.ToString() : "";
                }
            }
            catch (Exception)
            {
                //On error return "Not found"
                return "Not found";
            }
        }

        public static string GetExternalIpAddress()
        {
            try
            {
                //Get the External IP address from internet
                return new CSMWebClient().DownloadString($"http://{CSM.Settings.ApiServer}/api/ip");
            }
            catch (Exception e)
            {
                //On error return "Not found"
                Log.Error("Failed to request IP: " + e.Message);
                return "Not found";
            }
        }

        public static string GetVPNIpAddress()
        {
            try
            {
                //Create a new socket
                using (Socket socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, 0))
                {
                    // Try to connect to random address in 25.0.0.0/8 subnet used by Hamachi
                    socket.Connect("25.0.0.1", 65530);
                    // If local address used starts with 25., Hamachi is installed and active
                    if (socket.LocalEndPoint is IPEndPoint endPoint && endPoint.Address.GetAddressBytes()[0] == 25)
                    {
                        return endPoint.Address.ToString();
                    }
                }
            }
            catch (Exception)
            {
                // ignored
            }

            return null;
        }

        private class CacheEntry
        {
            public IPAddress Address;
            public bool Failed;
            public DateTime Expires;
        }

        private static readonly System.Collections.Generic.Dictionary<string, CacheEntry> _ipv4Cache =
            new System.Collections.Generic.Dictionary<string, CacheEntry>();

        private static readonly TimeSpan SuccessLifetime = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan FailureLifetime = TimeSpan.FromSeconds(30);

        /// <summary>
        ///     Resolves the IPv4 address of a host. Results (also failures) are cached, because this
        ///     is called from the simulation thread every few seconds (API server keep-alive) and a
        ///     blocking DNS lookup there stalls the game, especially without internet access.
        /// </summary>
        public static IPAddress GetIpv4(string host)
        {
            CacheEntry entry;
            lock (_ipv4Cache)
            {
                if (_ipv4Cache.TryGetValue(host, out entry) && DateTime.UtcNow < entry.Expires)
                {
                    if (entry.Failed)
                        throw new SocketException((int)SocketError.HostNotFound);
                    return entry.Address;
                }
            }

            entry = new CacheEntry();
            try
            {
                IPAddress ip;
                if (IPAddress.TryParse(host, out ip) && ip.AddressFamily == AddressFamily.InterNetwork)
                    entry.Address = ip;
                else
                    entry.Address = Dns.GetHostEntry(host).AddressList.FirstOrDefault(resolveAddress => resolveAddress.AddressFamily == AddressFamily.InterNetwork);
                entry.Expires = DateTime.UtcNow + SuccessLifetime;
                return entry.Address;
            }
            catch (Exception)
            {
                entry.Failed = true;
                entry.Expires = DateTime.UtcNow + FailureLifetime;
                throw;
            }
            finally
            {
                lock (_ipv4Cache)
                {
                    _ipv4Cache[host] = entry;
                }
            }
        }
    }
}
