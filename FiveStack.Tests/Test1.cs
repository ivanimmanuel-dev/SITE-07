using Microsoft.VisualStudio.TestTools.UnitTesting;
using FiveStack;

namespace FiveStack.Tests;

[TestClass]
public sealed class SensorReadingTests
{
    [TestMethod]
    public void IsTemperatureCritical_At31_ReturnsTrue()
    {
        bool result = SensorReading.IsTemperatureCritical(31.0);

        Assert.IsTrue(result);
    }

    [TestMethod]
    public void IsTemperatureCritical_At29_ReturnsFalse()
    {
        bool result = SensorReading.IsTemperatureCritical(29.0);

        Assert.IsFalse(result);
    }

    [TestMethod]
    public void IsTemperatureCritical_At30_ReturnsFalse()
    {
        bool result = SensorReading.IsTemperatureCritical(30.0);

        Assert.IsFalse(result);
    }
}
