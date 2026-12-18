using System;
using System.IO;
using AntingAnting;
using NUnit.Framework;
using UnityEngine;

public class MobileLayoutTests
{
    [TestCase(1280,720,2f)]
    [TestCase(1920,1080,3f)]
    [TestCase(2160,1080,3f)]
    [TestCase(2340,1080,3f)]
    [TestCase(2400,1080,3f)]
    [TestCase(2520,1080,3.5f)]
    [TestCase(2560,1600,2f)]
    [TestCase(2048,1536,2f)]
    public void ArtworkAndControlsFit(int width, int height, float density)
    {
        var crop = ChronicleUI.ArtworkCrop((float)width / height, 1671f / 941, true);
        Assert.That(crop.height * width / (crop.width * height), Is.EqualTo(1671f / 941).Within(.001f));
        Assert.That(crop.xMax, Is.GreaterThan(.934f));
        Assert.That(crop.xMin, Is.GreaterThan(-.5f));
        Assert.That(crop.yMin, Is.LessThan(.025f));
        Assert.That(crop.yMax, Is.GreaterThan(.88f));

        var placement = new ControlPlacement();
        var layout = new ControlLayout();
        foreach (bool cutout in new[] { false, true })
        foreach (var preset in new[] { "Default", "Left-handed", "Right-handed", "Compact" })
        foreach (float scale in new[] { .5f, 1f, 1.5f })
        foreach (var actions in new[] { ControlPlacement.StageActions, ControlPlacement.MapActions })
        {
            var safe = new Vector2(width - (cutout ? 84 * density : 0), height - (cutout ? 56 * density : 0));
            placement.UsePreset(preset);
            if (scale != 1)
                foreach (string action in actions) placement.Adjust(action, scale, .8f);
            layout.Arrange(placement, actions, safe.x / safe.y, 48 * density * 720 / safe.y);
            for (int i = 0; i < actions.Length; i++)
            {
                var center = Vector2.Scale(safe, layout[i].anchor);
                float radius = layout[i].diameter * safe.y / 1440;
                Assert.That(radius, Is.GreaterThanOrEqualTo(24 * density - .01f));
                Assert.That(center.x, Is.InRange(radius, safe.x - radius));
                Assert.That(center.y, Is.InRange(radius, safe.y - radius));
                if (actions[i] == "Move") Assert.That(center.x > safe.x / 2, Is.EqualTo(preset == "Left-handed"));
                if (actions[i] == "Attack") Assert.That(center.x > safe.x / 2, Is.EqualTo(preset != "Left-handed"));
                for (int j = 0; j < i; j++)
                {
                    float reach = radius + layout[j].diameter * safe.y / 1440;
                    float spacing = Vector2.Distance(center, Vector2.Scale(safe, layout[j].anchor)) - reach;
                    Assert.That(spacing, Is.GreaterThan(0), actions[i] + " and " + actions[j]);
                }
            }
        }
    }

    [Test]
    public void CustomLayoutMigrationIsIdempotent()
    {
        var p = new ControlPlacement { normalized = true, layoutVersion = 2, preset = "Custom" };
        var point = new Vector2(.73f, .32f);
        p.Move("Attack", point);
        p.Adjust("Attack", .52f, .63f);
        for (int i = 0; i < 2; i++)
        {
            p.Ensure(1, .8f);
            Assert.That(p.Position("Attack"), Is.EqualTo(point));
            Assert.That(p.Read("Attack").Opacity, Is.EqualTo(.63f));
            Assert.That(ControlPlacement.Size("Attack") * p.VisualScale("Attack"),
                Is.EqualTo(106f * 720 / 540 * .52f).Within(.001f));
        }
        p.Reset();
        Assert.That(p.VisualScale("Attack"), Is.EqualTo(1));
        Assert.That(ControlPlacement.Size("Attack"), Is.EqualTo(190.8f).Within(.001f));
        Assert.That(ControlPlacement.Size("Pause"), Is.EqualTo(92.5f));
    }

    [Test]
    public void IndependentPointersCancelAndResume()
    {
        var commands = new TouchCommands();
        Assert.That(commands.Down("Move", 11));
        Assert.That(commands.Down("Attack", 21));
        Assert.That(commands.Down("Attack", 35), Is.False);
        Assert.That(commands.Up("Move", 21, false), Is.False);
        foreach (string action in new[] { "Jump", "Dodge", "Special" })
        {
            Assert.That(commands.Down(action, 21), Is.False);
            Assert.That(commands.Down(action, 35));
            Assert.That(commands.Take(action));
            Assert.That(commands.Up(action, 35, false));
            Assert.That(commands.Owns("Move", 11) && commands.Owns("Attack", 21));
        }
        commands.Clear();
        Assert.That(commands.Held("Move") || commands.Held("Attack"), Is.False);
        Assert.That(commands.Down("Jump", 11));
        commands.Up("Jump", 11, true);
        Assert.That(commands.Take("Jump"), Is.False);
        Assert.That(commands.TakeCancellation("Jump"));
    }

    [Test]
    public void CampaignRestoresKeysAndMapControls()
    {
        var path = Path.Combine(Path.GetTempPath(), "Chronicles-" + Guid.NewGuid().ToString("N"));
        try
        {
            var c = Campaign.New(135, new Preferences());
            c.settings.placement.Reset();
            c.settings.placement.Adjust("Interact", 1.15f, .65f);
            c.settings.placement.Move("Interact", new Vector2(.77f, .23f));
            c.FinishStory("prologue");
            c.pendingStory = "medallion";
            c.FinishStory("medallion");
            foreach (string stage in Campaign.Stages)
            {
                string site = c.Site(stage);
                Assert.That(c.Collect(stage));
                Assert.That(c.Collect(stage), Is.False);
                var store = new CampaignStore(path);
                Assert.That(store.Save(c), Is.True, store.Notice);
                c = new CampaignStore(path).Load();
                Assert.That(c.Site(stage), Is.EqualTo(site));
                Assert.That(c.Collect(stage), Is.False);
                Assert.That(c.keys.Count, Is.EqualTo(Campaign.Index(stage) + 1));
                Assert.That(c.settings.placement.Position("Interact"), Is.EqualTo(new Vector2(.77f,.23f)));
                Assert.That(c.settings.placement.Read("Interact").Scale, Is.EqualTo(1.15f));
                c.Begin(stage, "shield");
                c.Win(stage);
                while (c.pendingStory != "" && c.pendingEnding == "") c.FinishStory(c.pendingStory);
            }
            Assert.That(c.pendingEnding, Is.EqualTo("good"));
        }
        finally { if (Directory.Exists(path)) Directory.Delete(path, true); }
    }
}
