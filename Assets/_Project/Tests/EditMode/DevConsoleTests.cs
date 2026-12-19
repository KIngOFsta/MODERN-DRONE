using ModernDrone.UI;
using NUnit.Framework;

namespace ModernDrone.Tests
{
    public class DevConsoleTests
    {
        [Test]
        public void Registry_ResolvesRegisteredName_ReportsUnknownWithoutThrowing_AndParsesArguments()
        {
            var registry = new DevConsoleRegistry();
            string seenArgs = null;
            registry.Register("fx.quality", "test", args => { seenArgs = args; return new[] { "ok" }; });
            registry.Register("boom", "test", _ => throw new System.InvalidOperationException("broken"));

            // A registered name resolves, and its argument string arrives trimmed.
            Assert.IsTrue(registry.TryGet("fx.quality", out var command));
            Assert.AreEqual("fx.quality", command.Name);
            CollectionAssert.AreEqual(new[] { "ok" }, registry.Execute("  fx.quality   2  "));
            Assert.AreEqual("2", seenArgs);

            // An unknown name prints one line that names it; nothing is thrown.
            string[] unknown = null;
            Assert.DoesNotThrow(() => unknown = registry.Execute("nope 1"));
            Assert.AreEqual(1, unknown.Length);
            StringAssert.Contains("nope", unknown[0]);

            // A handler that throws prints its message instead of breaking the console.
            var failed = registry.Execute("boom");
            Assert.AreEqual(1, failed.Length);
            StringAssert.Contains("broken", failed[0]);

            // The split: the name is the first word, the rest is the argument; no argument gives an empty string.
            Assert.IsTrue(DevConsoleRegistry.Parse("timescale\t0,5 ", out var name, out var args));
            Assert.AreEqual("timescale", name);
            Assert.AreEqual("0,5", args);
            Assert.IsTrue(DevConsoleRegistry.Parse("link", out name, out args));
            Assert.AreEqual("", args);
            Assert.IsFalse(DevConsoleRegistry.Parse("   ", out _, out _));
        }
    }
}
