using System;
using System.Text.RegularExpressions;

namespace FocusLock
{
    internal static class Rules
    {
        // Browsers may omit the scheme, "www." and the last slash.
        private static readonly Regex Home = new Regex(
            @"\A(?:(?<scheme>https?)://)?(?:www\.|m\.)?bilibili\.com\.?(?::(?<port>80|443))?/?(?:\?[^#\s]*)?(?:#(?!/[^?#])\S*)?\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        internal static bool IsHomepage(string address)
        {
            if (String.IsNullOrWhiteSpace(address) || address.Length > 16384) return false;
            Match hit = Home.Match(address.Trim());
            if (!hit.Success) return false;
            string port = hit.Groups["port"].Value, scheme = hit.Groups["scheme"].Value;
            return port.Length == 0 || scheme.Length == 0 ||
                port == (scheme.Equals("https", StringComparison.OrdinalIgnoreCase) ? "443" : "80");
        }

        internal static bool Supported(string process, string windowClass)
        {
            switch (process.ToLowerInvariant())
            {
                case "firefox": return windowClass == "MozillaWindowClass";
                case "chrome": case "msedge": case "brave": case "vivaldi":
                case "opera": case "quark": case "qqbrowser": case "360chrome":
                case "360se": case "360chromex":
                    return windowClass == "Chrome_WidgetWin_1";
                default: return false;
            }
        }
    }

    // A single frame during a tab switch is never enough to trigger an action.
    internal sealed class Confirmation
    {
        private IntPtr previous;
        private long since;
        internal void Reset() { previous = IntPtr.Zero; }

        internal bool Observe(IntPtr window, bool match, long now)
        {
            if (!match || window == IntPtr.Zero) { Reset(); return false; }
            if (previous != window || now - since > 1500)
            {
                previous = window;
                since = now;
                return false;
            }
            return now - since >= 220;
        }
    }
}
