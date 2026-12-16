using Game.Core.Diagnostics;
using UnityEngine;

namespace Game.Presentation.Diagnostics
{
    /// <summary>Routes Game.Core log messages to the Unity console.</summary>
    public sealed class UnityGameLogger : IGameLogger
    {
        public void Info(string message)
        {
            Debug.Log(message);
        }

        public void Warning(string message)
        {
            Debug.LogWarning(message);
        }

        public void Error(string message)
        {
            Debug.LogError(message);
        }
    }
}
