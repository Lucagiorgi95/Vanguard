namespace Game.Core.Diagnostics
{
    /// <summary>
    /// Logging abstraction so Game.Core stays free of UnityEngine.
    /// The presentation layer provides an implementation backed by UnityEngine.Debug.
    /// </summary>
    public interface IGameLogger
    {
        void Info(string message);

        void Warning(string message);

        void Error(string message);
    }

    /// <summary>
    /// Logger that discards everything; handy default for tests.
    /// Game.Core deliberately holds no static state, so there is no shared singleton.
    /// </summary>
    public sealed class NullGameLogger : IGameLogger
    {
        public void Info(string message)
        {
        }

        public void Warning(string message)
        {
        }

        public void Error(string message)
        {
        }
    }
}
