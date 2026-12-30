using ACE.Entity.Enum.Properties;
using ACE.Server.Managers;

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
        public void FullPassedUpTotalIsSentAtLogin()
        {
            Assert.IsTrue(SendOnLoginProperties.PropertiesInt64.Contains((ushort)PropertyInt64.AllegianceXPGenerated));
        }
    }
}
