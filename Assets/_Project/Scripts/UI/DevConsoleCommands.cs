using System;
using System.Collections.Generic;
using ModernDrone.Core;
using ModernDrone.Drone;
using UnityEngine;

namespace ModernDrone.UI
{
    /// <summary>
    /// The commands the developer console ships with. Each one reads a game system and guards its lookup, so a missing
    /// drone or mission prints a line instead of throwing.
    /// </summary>
    public static class DevConsoleCommands
    {
        /// <summary>
        /// Time scale limits of <c>timescale</c>. Deliberately abstract: a debug convenience, not a figure taken from any
        /// source. Zero stops the world, four runs it at four times speed.
        /// </summary>
        public const float MinTimeScale = 0f, MaxTimeScale = 4f;

        public static void RegisterBuiltIn(DevConsoleRegistry registry, Action clear)
        {
            registry.Register("help", "список команд", _ =>
            {
                var lines = new List<string>();
                foreach (var c in registry.Commands) lines.Add($"{c.Name} — {c.Help}");
                return lines.ToArray();
            });
            registry.Register("fx.quality", "качество эффектов 1–3 (без аргумента — текущее)", FxQuality);
            registry.Register("link", "качество связи дрона", Link);
            registry.Register("timescale", $"скорость времени {MinTimeScale:0}–{MaxTimeScale:0} (без аргумента — текущая)", TimeScale);
            registry.Register("clear", "очистить журнал", _ =>
            {
                clear?.Invoke();
                return new string[0];
            });
        }

        static string QualityName(int q) => q switch { 1 => "низкое", 2 => "среднее", 3 => "высокое", _ => "?" };

        static string[] FxQuality(string args)
        {
            if (args.Length == 0)
                return new[] { $"fx.quality = {FxRecipe.Quality} ({QualityName(FxRecipe.Quality)})" };
            if (!DevConsoleRegistry.TryParseInt(args, out int q) || q < 1 || q > 3)
                return new[] { "fx.quality: нужно 1, 2 или 3." };
            // The settings menu's path: write the saved setting, then notify. GraphicsQuality.Apply copies the setting into
            // FxRecipe.Quality on every notification and on scene load, so writing FxRecipe.Quality alone would be undone by
            // the next one. The value reaches the file with the next save, as it does from the menu.
            ControlSettings.Current.effectsQuality = q;
            ControlSettings.NotifyChanged();
            int now = FxRecipe.Quality;
            return new[] { $"fx.quality = {now} ({QualityName(now)})" };
        }

        static string[] Link(string _)
        {
            var drone = UnityEngine.Object.FindAnyObjectByType<DroneController>();
            if (drone == null) return new[] { "связь: дрона нет в сцене." };
            return new[] { $"связь: {drone.LinkQuality * 100f:0} %" + (drone.Failsafe ? " · failsafe" : "") };
        }

        static string[] TimeScale(string args)
        {
            if (args.Length == 0)
                return new[] { $"timescale = {Time.timeScale:0.##}" };
            if (!DevConsoleRegistry.TryParseNumber(args, out float value) || float.IsNaN(value) || float.IsInfinity(value))
                return new[] { "timescale: нужно число, например 0.5 или 2." };
            // GamePause owns the time scale while paused (0), so a value set now would run the world under the pause menu.
            if (GamePause.IsPaused)
                return new[] { "timescale: игра на паузе. Снимите паузу (Esc) и меняйте снова." };
            float clamped = Mathf.Clamp(value, MinTimeScale, MaxTimeScale);
            Time.timeScale = clamped;
            return new[]
            {
                Mathf.Approximately(clamped, value)
                    ? $"timescale = {clamped:0.##}"
                    : $"timescale = {clamped:0.##} (ограничено диапазоном {MinTimeScale:0}–{MaxTimeScale:0})",
            };
        }
    }
}
