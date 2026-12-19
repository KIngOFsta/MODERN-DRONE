using System;
using ModernDrone.Drone;
using NUnit.Framework;
using UnityEngine.InputSystem;

namespace ModernDrone.Tests
{
    /// <summary>
    /// The console gate as pure logic: while text entry is open the keyboard readers report no key and do not touch the
    /// device, and the drone is given a centred stick with its throttle, arm and mode kept. No OnGUI, no Input System.
    /// </summary>
    public class ConsoleInputGateTests
    {
        Func<Key, bool, bool> _savedReader;
        bool _savedOpen;
        int _deviceReads;

        [SetUp]
        public void SetUp()
        {
            _savedReader = ControlInput.KeyboardReader;
            _savedOpen = ControlInput.TextEntryOpen;
            _deviceReads = 0;
            // A fake keyboard in which every key is down; the real device is never read.
            ControlInput.KeyboardReader = (_, _) => { _deviceReads++; return true; };
            ControlInput.TextEntryOpen = false;
        }

        [TearDown]
        public void TearDown()
        {
            ControlInput.KeyboardReader = _savedReader;
            ControlInput.TextEntryOpen = _savedOpen;
        }

        [Test]
        public void KeyWasPressed_ReportsNoKeyWhileTextEntryIsOpen_AndDoesNotReadTheDevice()
        {
            ControlInput.TextEntryOpen = true;

            Assert.IsFalse(ControlInput.KeyWasPressed(Key.Enter));
            Assert.IsFalse(ControlInput.KeyWasPressed(Key.Space));
            Assert.AreEqual(0, _deviceReads, "a gated key must not reach the device read");
        }

        [Test]
        public void KeyIsHeld_ReportsNoKeyWhileTextEntryIsOpen_AndDoesNotReadTheDevice()
        {
            ControlInput.TextEntryOpen = true;

            Assert.IsFalse(ControlInput.KeyIsHeld(Key.W));
            Assert.IsFalse(ControlInput.KeyIsHeld(Key.LeftArrow));
            Assert.AreEqual(0, _deviceReads);
        }

        [Test]
        public void KeyAccessors_ReportNormallyWhileTextEntryIsClear()
        {
            ControlInput.TextEntryOpen = false;

            Assert.IsTrue(ControlInput.KeyWasPressed(Key.Enter));
            Assert.IsTrue(ControlInput.KeyIsHeld(Key.W));
            Assert.AreEqual(2, _deviceReads);
        }

        [Test]
        public void KeyAccessors_FollowTheFlagWhenItChanges()
        {
            ControlInput.TextEntryOpen = true;
            Assert.IsFalse(ControlInput.KeyWasPressed(Key.R));

            ControlInput.TextEntryOpen = false;
            Assert.IsTrue(ControlInput.KeyWasPressed(Key.R));
        }

        [Test]
        public void Centred_CentresTheSticks_AndKeepsThrottleArmAndMode()
        {
            var held = new DroneInputState
            {
                throttle = 0.7f, roll = 0.5f, pitch = -1f, yaw = 0.3f,
                armSwitch = true, mode = FlightMode.Angle, throttleAtRest = false, resetPressed = true,
            };

            var sent = DroneInputState.Centred(held);

            Assert.AreEqual(0f, sent.roll);
            Assert.AreEqual(0f, sent.pitch);
            Assert.AreEqual(0f, sent.yaw);
            // Thrust, arm and mode are the drone's own state: a zero throttle would cut the motors, a disarm would drop it.
            Assert.AreEqual(0.7f, sent.throttle);
            Assert.IsTrue(sent.armSwitch);
            Assert.AreEqual(FlightMode.Angle, sent.mode);
            // A reset is a one-frame request and must not repeat while the console is open.
            Assert.IsFalse(sent.resetPressed);
        }

        [Test]
        public void Centred_DoesNotChangeTheCommandItWasGiven()
        {
            var held = new DroneInputState { pitch = 1f, armSwitch = true };

            DroneInputState.Centred(held);

            Assert.AreEqual(1f, held.pitch);
        }
    }
}
