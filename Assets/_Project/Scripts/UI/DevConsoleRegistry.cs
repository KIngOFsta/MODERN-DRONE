using System;
using System.Collections.Generic;
using System.Globalization;

namespace ModernDrone.UI
{
    /// <summary>
    /// The developer console's command table: a name, a one-line help and a handler that takes the argument string and
    /// returns the lines to print. Plain C#, no engine calls, so the parsing and the table can be unit-tested.
    /// </summary>
    public sealed class DevConsoleRegistry
    {
        /// <summary>Runs a command. Gets everything after the name, trimmed (empty when there is none); returns the output lines.</summary>
        public delegate string[] Handler(string args);

        public sealed class Command
        {
            public readonly string Name;
            /// <summary>One line, shown by <c>help</c>.</summary>
            public readonly string Help;
            public readonly Handler Run;

            public Command(string name, string help, Handler run)
            {
                Name = name;
                Help = help;
                Run = run;
            }
        }

        readonly Dictionary<string, Command> _commands = new Dictionary<string, Command>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Every registered command, by name.</summary>
        public IEnumerable<Command> Commands
        {
            get
            {
                var list = new List<Command>(_commands.Values);
                list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
                return list;
            }
        }

        /// <summary>Adds a command. A name can be registered once; a duplicate is a programming error and throws at start-up.</summary>
        public void Register(string name, string help, Handler run)
        {
            if (string.IsNullOrWhiteSpace(name) || name.IndexOf(' ') >= 0)
                throw new ArgumentException("A command name is one word.", nameof(name));
            if (run == null) throw new ArgumentNullException(nameof(run));
            if (_commands.ContainsKey(name)) throw new ArgumentException($"Command '{name}' is already registered.", nameof(name));
            _commands.Add(name, new Command(name, help ?? "", run));
        }

        public bool TryGet(string name, out Command command)
        {
            command = null;
            return !string.IsNullOrEmpty(name) && _commands.TryGetValue(name, out command);
        }

        /// <summary>Splits a typed line into the command name (the first word) and the argument string (the rest, trimmed).</summary>
        public static bool Parse(string line, out string name, out string args)
        {
            name = "";
            args = "";
            if (string.IsNullOrWhiteSpace(line)) return false;
            string text = line.Trim();
            int space = text.IndexOfAny(new[] { ' ', '\t' });
            if (space < 0)
            {
                name = text;
                return true;
            }
            name = text.Substring(0, space);
            args = text.Substring(space + 1).Trim();
            return true;
        }

        /// <summary>
        /// Runs one typed line and returns what to print. Never throws: an unknown name prints a line saying so, and a
        /// handler that throws prints its message (a debug console must survive a missing system).
        /// </summary>
        public string[] Execute(string line)
        {
            if (!Parse(line, out var name, out var args)) return new string[0];
            if (!TryGet(name, out var command))
                return new[] { $"неизвестная команда: {name}. help — список команд." };
            try
            {
                return command.Run(args) ?? new string[0];
            }
            catch (Exception e)
            {
                return new[] { $"ошибка в {name}: {e.Message}" };
            }
        }

        /// <summary>A whole number from the text, or false. Reads the invariant culture only.</summary>
        public static bool TryParseInt(string text, out int value) =>
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);

        /// <summary>A decimal number from the text; a comma is accepted for the dot (Russian keyboards type it).</summary>
        public static bool TryParseNumber(string text, out float value) =>
            float.TryParse((text ?? "").Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
