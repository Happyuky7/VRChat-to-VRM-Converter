// Happyuky7 VRM Converter - what happened during an export (shown in the window and the Console)
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Happyuky7.VRChatToVRMConverter.Editor
{
    internal sealed class H7Report
    {
        public readonly List<string> infos = new List<string>();
        public readonly List<string> warnings = new List<string>();
        public readonly List<string> outputs = new List<string>();

        public void Info(string message)
        {
            infos.Add(message);
            Debug.Log("[Happyuky7 VRM] " + message);
        }

        public void Warn(string message)
        {
            warnings.Add(message);
            Debug.LogWarning("[Happyuky7 VRM] " + message);
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            foreach (var o in outputs) sb.AppendLine("✔ " + o);
            foreach (var i in infos) sb.AppendLine("• " + i);
            foreach (var w in warnings) sb.AppendLine("⚠ " + w);
            return sb.ToString();
        }
    }
}
