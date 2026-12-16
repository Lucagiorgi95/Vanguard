using System.Collections.Generic;
using Game.Core.Diagnostics;
using Game.Core.Localization;
using NUnit.Framework;

namespace Game.Tests.Core
{
    public sealed class LocalizationTests
    {
        private sealed class RecordingLogger : IGameLogger
        {
            public readonly List<string> Warnings = new List<string>();
            public readonly List<string> Errors = new List<string>();

            public void Info(string message)
            {
            }

            public void Warning(string message)
            {
                Warnings.Add(message);
            }

            public void Error(string message)
            {
                Errors.Add(message);
            }
        }

        private static LocalizationService Create(RecordingLogger logger)
        {
            var strings = new Dictionary<string, string>
            {
                { "hello", "Ciao" },
                { "hp", "Base: {0}/{1}" },
                { "broken", "Valore {1" },
                { "decimal", "{0:0.0}" },
            };
            return new LocalizationService(strings, logger);
        }

        [Test]
        public void Get_ReturnsTheString()
        {
            Assert.AreEqual("Ciao", Create(new RecordingLogger()).Get("hello"));
        }

        [Test]
        public void MissingKey_IsVisibleAndLoggedOnce()
        {
            var logger = new RecordingLogger();
            var strings = Create(logger);

            Assert.AreEqual("#nope#", strings.Get("nope"));
            strings.Get("nope");

            Assert.AreEqual(1, logger.Warnings.Count);
        }

        [Test]
        public void Format_FillsArguments()
        {
            Assert.AreEqual("Base: 7/20", Create(new RecordingLogger()).Format("hp", 7, 20));
        }

        [Test]
        public void Format_UsesItalianDecimalSeparator()
        {
            Assert.AreEqual("1,5", Create(new RecordingLogger()).Format("decimal", 1.5));
        }

        [Test]
        public void Format_WithBrokenPattern_DoesNotThrow()
        {
            var logger = new RecordingLogger();

            Assert.AreEqual("Valore {1", Create(logger).Format("broken", 1));
            Assert.AreEqual(1, logger.Errors.Count);
        }
    }
}
