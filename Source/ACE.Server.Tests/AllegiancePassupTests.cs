using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;

using ACE.Entity;
using ACE.Entity.Enum.Properties;
using ACE.Entity.Models;
using ACE.Server.Entity;
using ACE.Server.Managers;
using ACE.Server.Network.GameAction.Actions;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ACE.Server.Tests
{
    [TestClass]
    public class AllegiancePassupTests
    {
        [TestMethod]
        [DataRow(0ul, 100ul, (ulong)long.MaxValue, 100ul)]
        [DataRow(4294967295ul, 1000ul, (ulong)long.MaxValue, 4294968295ul)] // counts on past 32 bits
        [DataRow(4294967290ul, 1000ul, 4294967295ul, 4294967295ul)]         // offline_xp_passup_limit on
        [DataRow(9000000000ul, 1000ul, 4294967295ul, 4294967295ul)]         // limit turned back on over a bigger pool
        [DataRow((ulong)long.MaxValue - 5, 1000ul, (ulong)long.MaxValue, (ulong)long.MaxValue)]
        [DataRow((ulong)long.MaxValue, ulong.MaxValue, (ulong)long.MaxValue, (ulong)long.MaxValue)]
        public void PassupTotalsStopAtTheirLimit(ulong current, ulong amount, ulong limit, ulong expected)
        {
            Assert.AreEqual(expected, AllegianceManager.AddCapped(current, amount, limit));
        }

        [TestMethod]
        [DataRow(new byte[0], false)] // the original client's request ends here
        [DataRow(new byte[] { (byte)'X', (byte)'P', (byte)'6', (byte)'4' }, true)]
        [DataRow(new byte[] { 0, 0, 0, 0 }, false)]
        [DataRow(new byte[] { (byte)'X', (byte)'P' }, false)]
        [DataRow(new byte[] { (byte)'X', (byte)'P', (byte)'6', (byte)'4', 0 }, false)]
        public void OnlyAClientThatAsksGetsTheFullTotal(byte[] trailer, bool asked)
        {
            using var reader = new System.IO.BinaryReader(new System.IO.MemoryStream(trailer));
            Assert.AreEqual(asked, GameActionAllegianceUpdateRequest.WantsFullTotal(reader));
        }

        private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;

        private static OfflinePlayer Vassal(uint id, long total)
        {
            var player = (OfflinePlayer)RuntimeHelpers.GetUninitializedObject(typeof(OfflinePlayer));
            var biota = new Biota { Id = id, PropertiesInt64 = new Dictionary<PropertyInt64, long> { [PropertyInt64.AllegianceXPGenerated] = total } };
            typeof(OfflinePlayer).GetField("<Biota>k__BackingField", Hidden).SetValue(player, biota);
            typeof(OfflinePlayer).GetField("<Guid>k__BackingField", Hidden).SetValue(player, new ObjectGuid(id));
            typeof(OfflinePlayer).GetField("BiotaDatabaseLock").SetValue(player, new ReaderWriterLockSlim());
            return player;
        }

        [TestMethod]
        public void VassalsTotalsThePanelCantHoldAreSentWhole()
        {
            const uint small = 0x5FFFFF01, big = 0x5FFFFF02;
            var players = (Dictionary<uint, OfflinePlayer>)typeof(PlayerManager).GetField("offlinePlayers", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            var node = new AllegianceNode(new ObjectGuid(0x5FFFFF00), null) { Vassals = new Dictionary<uint, AllegianceNode>() };
            foreach (var id in new[] { small, big })
                node.Vassals[id] = new AllegianceNode(new ObjectGuid(id), null, node, node);

            players[small] = Vassal(small, uint.MaxValue);
            players[big] = Vassal(big, 98765432109);
            try
            {
                Assert.AreEqual(0, new AllegianceNode(new ObjectGuid(small), null).VassalsXPBeyondPanel().Count(), "No vassals.");

                var message = node.VassalsXPBeyondPanel().Single(); // the smaller total fits the panel's own message
                var expected = new byte[] { 0xD0, 0x02, 0, 0, 0 }.Concat(BitConverter.GetBytes(big))
                    .Concat(BitConverter.GetBytes(9001u)).Concat(BitConverter.GetBytes(98765432109L)).ToArray();
                CollectionAssert.AreEqual(expected, message.Data.ToArray());
            }
            finally
            {
                players.Remove(small);
                players.Remove(big);
            }
        }

        [TestMethod]
        public void FullPassedUpTotalIsNotSentUnasked()
        {
            Assert.IsFalse(SendOnLoginProperties.PropertiesInt64.Contains((ushort)PropertyInt64.AllegianceXPGenerated));
        }
    }
}
