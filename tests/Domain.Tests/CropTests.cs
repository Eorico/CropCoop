using Domain.Common;
using Domain.Crops.Entities;
using Domain.Crops.Events;
using Domain.Crops.ValueObjects;
using Domain.Farms.ValueObjects;
using Domain.Identity.ValueObjects;

namespace Domain.Tests;

// Controlled time: every case plants at T0 and looks at T0 + some hours.
public class CropTests
{
    private static readonly DateTime T0 = new(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly WeatherReading Sunny = WeatherReading.Clear(Weather.Sunny);

    // seedling 6h, vegetative 24h, mature 72h, water every 12h, fertilize every 24h, yields 6
    private static readonly CropDefinition Pechay = new("pechay", "Pechay",
        TimeSpan.FromHours(6), TimeSpan.FromHours(24), TimeSpan.FromHours(72),
        TimeSpan.FromHours(12), TimeSpan.FromHours(24), 6, "heads");

    private static DateTime At(double hours) => T0.AddHours(hours);
    private static Crop NewCrop() => Crop.Plant(LearnerId.New(), FarmId.New(), PlotId.New(), Pechay, T0);

    [Theory]
    [InlineData(0, GrowthStage.Seed)]
    [InlineData(5.9, GrowthStage.Seed)]
    [InlineData(6, GrowthStage.Seedling)]
    [InlineData(24, GrowthStage.Vegetative)]
    [InlineData(71.9, GrowthStage.Vegetative)]
    [InlineData(72, GrowthStage.Mature)]
    public void Stage_comes_from_time_since_planting(double hours, GrowthStage expected)
    {
        Assert.Equal(expected, NewCrop().StageAt(At(hours), Pechay));
    }

    [Theory]
    [InlineData(0, SoilMoisture.Wet)]
    [InlineData(6, SoilMoisture.Moist)]
    [InlineData(12, SoilMoisture.Dry)]
    [InlineData(24, SoilMoisture.Wilting)]
    public void Soil_dries_out_after_watering(double hours, SoilMoisture expected)
    {
        Assert.Equal(expected, NewCrop().MoistureAt(At(hours), Pechay, Sunny));
    }

    [Fact]
    public void Hot_weather_dries_soil_twice_as_fast_and_rain_waters_it()
    {
        var crop = NewCrop();

        Assert.Equal(SoilMoisture.Dry, crop.MoistureAt(At(6), Pechay, WeatherReading.Clear(Weather.Hot)));
        Assert.Equal(SoilMoisture.Wet, crop.MoistureAt(At(30), Pechay, new WeatherReading(Weather.Rainy, At(30))));
        // Rained at hour 28, sunny now at hour 30: soil counts as watered at 28.
        Assert.Equal(SoilMoisture.Wet, crop.MoistureAt(At(30), Pechay, new WeatherReading(Weather.Sunny, At(28))));
    }

    [Theory]
    [InlineData(1, CareVerdict.Overwatered, false)]
    [InlineData(8, CareVerdict.WateredMoistSoil, false)]
    [InlineData(13, CareVerdict.WateredDrySoil, true)]
    [InlineData(30, CareVerdict.RevivedWiltingPlant, true)]
    public void Watering_is_judged_by_soil_moisture(double hours, CareVerdict verdict, bool correct)
    {
        var crop = NewCrop();

        var outcome = crop.Water(At(hours), Pechay, Sunny);

        Assert.Equal(verdict, outcome.Verdict);
        Assert.Equal(correct, outcome.IsCorrect);
        Assert.Equal(At(hours), crop.LastWateredAtUtc);
        Assert.Equal(correct ? 0 : 1, crop.Mistakes);
        Assert.Contains(crop.DomainEvents, e => e is CropCared);
    }

    [Fact]
    public void Watering_in_the_rain_is_wrong()
    {
        var outcome = NewCrop().Water(At(20), Pechay, new WeatherReading(Weather.Rainy, At(20)));
        Assert.Equal(CareVerdict.WateredInRain, outcome.Verdict);
        Assert.False(outcome.IsCorrect);
    }

    [Fact]
    public void Fertilizer_is_judged_by_stage_moisture_and_last_feeding()
    {
        var crop = NewCrop();

        Assert.Equal(CareVerdict.FertilizedSeed, crop.Fertilize(At(2), Pechay, Sunny).Verdict);

        Assert.Equal(CareVerdict.FertilizedTooSoon, crop.Fertilize(At(25), Pechay, Sunny).Verdict);   // 23h after the last feeding
        var good = crop.Fertilize(At(50), Pechay, new WeatherReading(Weather.Cloudy, At(49)));          // rained an hour ago
        Assert.Equal(CareVerdict.Fertilized, good.Verdict);
        Assert.True(good.IsCorrect);

        Assert.Equal(CareVerdict.FertilizedDrySoil, NewCrop().Fertilize(At(30), Pechay, Sunny).Verdict);
        Assert.Equal(CareVerdict.FertilizedMatureCrop, NewCrop().Fertilize(At(80), Pechay, Sunny).Verdict);
    }

    [Fact]
    public void No_early_harvest()
    {
        var crop = NewCrop();
        Assert.Throws<DomainException>(() => crop.Harvest(At(71), Pechay, Sunny));
        Assert.False(crop.IsHarvested);
    }

    [Fact]
    public void Harvest_once_with_full_yield_when_cared_for_well()
    {
        var crop = NewCrop();
        crop.Water(At(13), Pechay, Sunny);
        crop.Water(At(26), Pechay, Sunny);
        crop.Water(At(39), Pechay, Sunny);
        crop.Water(At(52), Pechay, Sunny);
        crop.Water(At(65), Pechay, Sunny);

        var harvest = crop.Harvest(At(72), Pechay, Sunny);

        Assert.Equal(new HarvestYield(6, "heads"), harvest);
        Assert.Equal(6, crop.HarvestedQuantity);
        Assert.Equal(GrowthStage.Mature, crop.StageAt(At(500), Pechay));
        Assert.Throws<DomainException>(() => crop.Harvest(At(73), Pechay, Sunny));
        Assert.Throws<DomainException>(() => crop.Water(At(73), Pechay, Sunny));
        Assert.Contains(crop.DomainEvents, e => e is CropHarvested);
    }

    [Fact]
    public void Mistakes_and_wilting_lower_the_yield_but_never_below_one()
    {
        var careless = NewCrop();
        careless.Water(At(1), Pechay, Sunny);        // overwatered
        careless.Fertilize(At(2), Pechay, Sunny);    // seed
        Assert.Equal(6 - 2 - 1, careless.Harvest(At(80), Pechay, Sunny).Quantity);   // also wilting

        var hopeless = NewCrop();
        for (var i = 0; i < 10; i++) hopeless.Water(At(1 + i * 0.1), Pechay, Sunny);
        Assert.Equal(1, hopeless.Harvest(At(80), Pechay, Sunny).Quantity);
    }

    [Fact]
    public void Crop_definition_rejects_stages_out_of_order()
    {
        Assert.Throws<DomainException>(() => new CropDefinition("x", "X",
            TimeSpan.FromHours(10), TimeSpan.FromHours(5), TimeSpan.FromHours(20),
            TimeSpan.FromHours(1), TimeSpan.FromHours(1), 1, "u"));
    }
}
