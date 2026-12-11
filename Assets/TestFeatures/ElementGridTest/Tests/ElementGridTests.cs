using NUnit.Framework;
using Unity.Collections;

namespace ElementGrid.Tests
{
    public class ElementGridTests
    {
        [TestCase(true)]
        [TestCase(false)]
        public void SpreadIncludesSourceAndMovesOnlyOneCell(bool electricity)
        {
            using var input = new NativeArray<Tile>(5, Allocator.Temp);
            var src = input;
            using var dst = new NativeArray<Tile>(5, Allocator.Temp);
            for (int i = 0; i < 5; i++)
                src[i] = electricity ? new Tile { water = 1 } : new Tile { wood = 1 };
            var middle = src[2];
            if (electricity) middle.charge = 90; else middle.fire = 90;
            src[2] = middle;
            new SpreadJob { source = src, result = dst, width = 5, fireStep = true }.Execute();
            for (int i = 0; i < 5; i++)
                Assert.AreEqual(i >= 1 && i <= 3 ? 30 : 0, electricity ? dst[i].charge : dst[i].fire);
        }

        [Test]
        public void NoRowWrapAndNoLossOnIsolatedTile()
        {
            using var input = new NativeArray<Tile>(4, Allocator.Temp);
            var src = input;
            using var dst = new NativeArray<Tile>(4, Allocator.Temp);
            src[1] = new Tile { charge = 8, fire = 6 };
            src[2] = new Tile { water = 9, wood = 9 };
            new SpreadJob { source = src, result = dst, width = 2, fireStep = true }.Execute();
            Assert.AreEqual(8, dst[1].charge);
            Assert.AreEqual(6, dst[1].fire);
            Assert.AreEqual(0, dst[2].charge + dst[2].fire);
        }

        [Test]
        public void WaterGrowsWoodOnlyOnce()
        {
            var tile = new Tile { water = 8, wood = 1 };
            tile.React();
            Assert.AreEqual(7, tile.water);
            Assert.AreEqual(2, tile.wood);
        }

        [Test]
        public void WindPaysForAnExtraSpreadStep()
        {
            using var input = new NativeArray<Tile>(2, Allocator.Temp);
            using var dst = new NativeArray<Tile>(2, Allocator.Temp);
            var src = input;
            src[0] = new Tile { fire = 10, wind = 1 };
            src[1] = new Tile { wood = 1 };
            var job = new SpreadJob { source = src, result = dst, width = 2 };
            job.Execute();
            Assert.AreEqual(5, dst[1].fire);
            Assert.AreEqual(0, dst[0].wind);
            src[0] = new Tile { fire = 10 };
            job.Execute();
            Assert.AreEqual(0, dst[1].fire);
        }

        [Test]
        public void WoodLimitsChargeAndSparkStartsWindAssistedBurn()
        {
            var tile = new Tile { wood = 5, charge = 90, wind = 1 };
            tile.React();
            Assert.AreEqual(2, tile.wood);
            Assert.AreEqual(2.7f, tile.fire, 0.0001f);
            Assert.AreEqual(0.3f, tile.wind, 0.0001f);
            Assert.AreEqual(8.5f, tile.charge);
        }

        [Test]
        public void SameSeedRecreatesAllChannels()
        {
            var a = ElementMap.Generate(4, 3, 123);
            var b = ElementMap.Generate(4, 3, 123);
            CollectionAssert.AreEqual(a, b);
            Assert.AreEqual(12, a.Length);
        }
    }
}
