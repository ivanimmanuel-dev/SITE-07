using Microsoft.VisualStudio.TestTools.UnitTesting;
using FiveStack;

namespace FiveStack.Tests;

[TestClass]
public sealed class SensorReadingTests
{
    [TestMethod]
    public void IsTemperatureCritical_Above40_ReturnsTrue()
    {
        bool result = SensorReading.IsTemperatureCritical(45.0);

        Assert.IsTrue(result);
    }

    [TestMethod]
    public void IsTemperatureCritical_Below40_ReturnsFalse()
    {
        bool result = SensorReading.IsTemperatureCritical(25.0);

        Assert.IsFalse(result);
    }

    [TestMethod]
    public void IsTemperatureCritical_At40_ReturnsFalse()
    {
        bool result = SensorReading.IsTemperatureCritical(40.0);

        Assert.IsFalse(result);
    }
}
