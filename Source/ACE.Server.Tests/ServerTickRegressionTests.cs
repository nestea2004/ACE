using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

using ACE.Entity;
using ACE.Entity.Enum;
using ACE.Entity.Enum.Properties;
using ACE.Server.Entity;
using ACE.Server.Entity.Actions;
using ACE.Server.Managers;
using ACE.Server.Network;
using ACE.Server.Network.Managers;
using ACE.Server.Physics;
using ACE.Server.WorldObjects;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ACE.Server.Tests
{
    /// <summary>
    /// Checks that need no DAT files, config or database, so that they run on every build.
    /// </summary>
    [TestClass, DoNotParallelize]
    public class ServerTickRegressionTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        private static T Settled<T>(PhysicsState state, bool active) where T : WorldObject
        {
            var item = (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
            SetOwner(item, wielder: null);

            // Past its first two updates, which every new object gets
            var physics = new PhysicsObj { State = state, InitialUpdates = 2 };
            if (active)
                physics.TransientState |= TransientStateFlags.Active;
            typeof(WorldObject).GetProperty(nameof(WorldObject.PhysicsObj)).SetValue(item, physics);
            return item;
        }

        private static void SetOwner(WorldObject item, uint? wielder) =>
            typeof(WorldObject).GetProperty("ephemeralPropertyInstanceIds", PrivateInstance).SetValue(item,
                new Dictionary<PropertyInstanceId, uint?> { [PropertyInstanceId.Container] = null, [PropertyInstanceId.Wielder] = wielder });

        [TestMethod]
        public void LandblockKeepsTickingAFallingVRDropUntilItSettles()
        {
            var item = Settled<GenericObject>(PhysicsState.Gravity, active: true);
            Assert.IsFalse(item.PhysicsCanNeedUpdate(), "Ordinary settled loot is not ticked.");
            item.IsVRFallingDrop = true;
            Assert.IsTrue(item.PhysicsCanNeedUpdate(), "A drop must be ticked for its whole fall, not only its first two updates.");
            item.IsVRFallingDrop = false;
            Assert.IsFalse(item.PhysicsCanNeedUpdate(), "Landing ends the ticks.");
        }

        [TestMethod]
        public void LandblockKeepsTickingAStalledProjectileUntilItsTimeout()
        {
            var spell = Settled<SpellProjectile>(PhysicsState.Missile, active: false);
            Assert.IsTrue(spell.PhysicsCanNeedUpdate(), "A stalled spell projectile must still reach its timeout.");

            var arrow = Settled<GenericObject>(PhysicsState.Missile, active: false);
            Assert.IsFalse(arrow.PhysicsCanNeedUpdate(), "Ammunition lying in the world was never launched and must not expire.");
            arrow.ProjectileSource = spell;
            Assert.IsTrue(arrow.PhysicsCanNeedUpdate(), "A launched arrow must still reach its timeout.");
            SetOwner(arrow, wielder: 1);
            Assert.IsFalse(arrow.PhysicsCanNeedUpdate(), "Equipped ammunition is not in flight.");
        }

        [TestMethod]
        public void ReopeningAVendorDoesNotStackCloseChecks()
        {
            var vendor = (Vendor)RuntimeHelpers.GetUninitializedObject(typeof(Vendor));
            var schedule = typeof(Vendor).GetMethod("ScheduleCloseCheck", PrivateInstance);
            var heap = (ICollection)typeof(DelayManager).GetField("delayHeap", PrivateInstance).GetValue(WorldManager.DelayManager);
            var before = heap.Count;
            try
            {
                schedule.Invoke(vendor, null);
                schedule.Invoke(vendor, null); // closed and reopened before the check ran
                Assert.AreEqual(before + 1, heap.Count, "Only one close check may be waiting.");

                vendor.CheckClose(); // no customer: the check ends
                schedule.Invoke(vendor, null);
                Assert.AreEqual(before + 2, heap.Count, "The next customer starts a new check.");
            }
            finally
            {
                // The checks left behind belong to a vendor that is not in a world
                heap.GetType().GetMethod("Clear").Invoke(heap, null);
            }
        }

        private delegate int WriteOptionalHeaders(NetworkBundle bundle, Span<byte> buffer, ref PacketHeaderFlags flags);

        /// <summary>
        /// The mod patches private server methods by name, so only running it shows that they still fit.
        /// </summary>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void SkyPreviewModPatchesTheServersTimeSync(bool ack)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); // as Program does, for the mod's chat text
            typeof(SocketManager).GetField("listeners", BindingFlags.Static | BindingFlags.NonPublic).SetValue(null, Array.Empty<ConnectionListener>());

            var admin = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player));
            typeof(WorldObject).GetProperty("ephemeralPropertyBools", PrivateInstance)
                .SetValue(admin, new Dictionary<PropertyBool, bool?> { [PropertyBool.IsAdmin] = true });

            var session = new Session(null, new IPEndPoint(IPAddress.Loopback, 0), 0, 1);
            typeof(Session).GetProperty(nameof(Session.Player)).SetValue(session, admin);
            var other = new Session(null, new IPEndPoint(IPAddress.Loopback, 0), 0, 1);

            (byte[] Body, double Time) Sync(Session who)
            {
                var write = typeof(NetworkSession).GetMethod("WriteOptionalHeaders", PrivateInstance)
                    .CreateDelegate<WriteOptionalHeaders>(who.Network);
                var buffer = new byte[64];
                var flags = PacketHeaderFlags.EncryptedChecksum;
                var size = write(new NetworkBundle { SendAck = ack, TimeSync = true, ClientTime = 120f }, buffer, ref flags);
                return (buffer[..size], BitConverter.ToDouble(buffer, ack ? sizeof(uint) : 0));
            }

            var clock = typeof(Timers).GetProperty(nameof(Timers.PortalYearTicks));
            var start = Timers.PortalYearTicks;
            var mod = new LocalSkyPreview.Mod();
            mod.Initialize();
            try
            {
                LocalSkyPreview.Mod.Timelapse(session, "4");
                clock.SetValue(null, start + 10);

                var (body, time) = Sync(session);
                var (otherBody, otherTime) = Sync(other);
                Assert.AreEqual(start + 40, time, 1e-5, "The previewing session gets the accelerated clock.");
                Assert.AreEqual(start + 10, otherTime, 1e-5, "Other sessions keep the server's clock.");
                Assert.AreEqual(otherBody.Length, body.Length);
                if (ack)
                    CollectionAssert.AreEqual(otherBody[..sizeof(uint)], body[..sizeof(uint)], "The ACK is untouched.");
            }
            finally
            {
                mod.Dispose();
                clock.SetValue(null, start);
            }
        }
    }
}
