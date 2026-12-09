using Domain.Common;
using Domain.Crops.ValueObjects;
using Domain.Identity.ValueObjects;
using Domain.Poultry.Entities;
using Domain.Poultry.ValueObjects;

namespace Domain.Tests;

public class PoultryTests
{
    private static readonly DateTime T0 = new(2026, 6, 1, 8, 0, 0, DateTimeKind.Utc);
    // Lays from 10h, an egg every 4h, a feeding lasts 12h, water 8h, nest holds 3.
    private static readonly BreedDefinition Hen = new("hen", "Hen",
        TimeSpan.FromHours(10), TimeSpan.FromHours(4), TimeSpan.FromHours(12), TimeSpan.FromHours(8), 3);
    private static readonly WeatherReading Clear = WeatherReading.Clear();
    private static DateTime At(double hours) => T0.AddHours(hours);

    private static Chicken NewChick() => Chicken.Acquire(LearnerId.New(), CoopId.New(), Hen, "Inahin", T0);

    // Keep her fed and watered (correctly-timed care) at these hours.
    private static void Tend(Chicken c, params double[] hours)
    {
        foreach (var h in hours)
        {
            c.Feed(At(h), Hen, Clear, c.FeedItemFor(At(h), Hen));
            c.Water(At(h), Hen, Clear);
        }
    }

    [Theory]
    [InlineData(9.9, LifeStage.Chick, "feed-starter")]
    [InlineData(10, LifeStage.Layer, "feed-layer")]
    public void A_chick_becomes_a_layer_at_laying_age_and_changes_feed(double hours, LifeStage stage, string feed)
    {
        var c = NewChick();
        Assert.Equal(stage, c.StageAt(At(hours), Hen));
        Assert.Equal(feed, c.FeedItemFor(At(hours), Hen));
    }

    [Theory]
    [InlineData(11.9, FeedState.Fed)]
    [InlineData(12, FeedState.Hungry)]
    [InlineData(24, FeedState.Starving)]
    public void Hunger_follows_the_feed_interval(double hours, FeedState expected) =>
        Assert.Equal(expected, NewChick().FeedStateAt(At(hours), Hen));

    [Fact]
    public void Birds_get_thirsty_twice_as_fast_on_hot_days()
    {
        var c = NewChick();
        Assert.Equal(WaterState.Watered, c.WaterStateAt(At(5), Hen, Clear));
        Assert.Equal(WaterState.Thirsty, c.WaterStateAt(At(5), Hen, WeatherReading.Clear(Weather.Hot)));
    }

    [Fact]
    public void Feeding_is_judged_and_wrong_feed_is_not_eaten()
    {
        var c = NewChick();

        Assert.Equal(PoultryVerdict.FedTooSoon, c.Feed(At(1), Hen, Clear, "feed-starter").Verdict);
        Assert.Equal(PoultryVerdict.WrongFeedForStage, c.Feed(At(14), Hen, Clear, "feed-starter").Verdict);   // a layer now
        Assert.Equal(FeedState.Hungry, c.FeedStateAt(At(14), Hen));                                           // so still hungry
        var right = c.Feed(At(14), Hen, Clear, "feed-layer");

        Assert.True(right.IsCorrect);
        Assert.Equal(PoultryVerdict.FedHungryBird, right.Verdict);
        Assert.Equal(PoultryVerdict.FedStarvingBird, NewChick().Feed(At(30), Hen, Clear, "feed-layer").Verdict);
        Assert.Equal(2, c.Mistakes);
    }

    [Fact]
    public void No_eggs_before_laying_age_then_one_per_interval()
    {
        var c = NewChick();
        Tend(c, 7);   // fed and watered until 15h at least (water lasts to 15h, feed to 19h)

        Assert.Equal(0, c.EggsReadyAt(At(10), Hen, Clear));
        Assert.Equal(0, c.EggsReadyAt(At(13.9), Hen, Clear));
        Assert.Equal(1, c.EggsReadyAt(At(14), Hen, Clear));
        Assert.Null(c.NextEggAtUtc(At(14), Hen, Clear));       // the next would be at 18h, but water runs out at 15h
        Tend(c, 14);
        Assert.Equal(At(18), c.NextEggAtUtc(At(14), Hen, Clear));
    }

    [Fact]
    public void A_hungry_or_thirsty_hen_stops_laying()
    {
        var c = NewChick();
        Tend(c, 7);   // water runs out at 15h

        Assert.Equal(1, c.EggsReadyAt(At(15), Hen, Clear));
        Assert.Equal(1, c.EggsReadyAt(At(40), Hen, Clear));   // nothing more while thirsty
        Assert.Null(c.NextEggAtUtc(At(40), Hen, Clear));

        Tend(c, 40);                                            // back on track from 40h
        Assert.Equal(2, c.EggsReadyAt(At(43), Hen, Clear));    // 5h banked before + 3h now = 8h = 2 eggs
    }

    [Fact]
    public void The_nest_holds_only_so_many_eggs_and_collecting_empties_it_once()
    {
        var c = NewChick();
        Tend(c, 6, 12, 18, 24, 30);   // fed and watered from 10h to 38h

        Assert.Equal(3, c.EggsReadyAt(At(36), Hen, Clear));   // 26h of laying, but the nest holds 3
        Assert.Equal(3, c.CollectEggs(At(36), Hen, Clear));
        Assert.Equal(0, c.EggsReadyAt(At(36), Hen, Clear));
        Assert.Throws<DomainException>(() => c.CollectEggs(At(36), Hen, Clear));
        Assert.Equal((1, 3), (c.Collections, c.EggsCollected));
        Tend(c, 36);
        Assert.Equal(1, c.EggsReadyAt(At(40), Hen, Clear));   // laying resumes into the empty nest
    }

    [Fact]
    public void The_coop_holds_its_capacity_and_cleaning_is_judged()
    {
        var coop = Coop.Build(LearnerId.New(), T0);
        for (var i = 0; i < Coop.StarterCapacity; i++) coop.Admit(ChickenId.New());

        Assert.True(coop.IsFull);
        Assert.Throws<DomainException>(() => coop.Admit(ChickenId.New()));
        Assert.Equal(CoopCleanliness.Clean, coop.CleanlinessAt(At(47)));
        Assert.Equal(CoopCleanliness.Dirty, coop.CleanlinessAt(At(48)));
        Assert.Equal(CoopCleanliness.Filthy, coop.CleanlinessAt(At(96)));

        Assert.False(coop.Clean(At(10)).IsCorrect);
        Assert.Equal(PoultryVerdict.CleanedDirtyCoop, coop.Clean(At(70)).Verdict);
        Assert.Equal(PoultryVerdict.CleanedFilthyCoop, coop.Clean(At(200)).Verdict);
    }
}
