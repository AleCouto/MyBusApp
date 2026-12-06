using System.IO.Compression;
using System.Text.Json;
using MyBusApp.Tools.GtfsDataGenerator;
using Xunit;

namespace MyBusApp.Tests;

public sealed class GtfsDataGeneratorTests
{
    [Fact]
    public void Generate_writes_basic_gtfs_data_and_preserves_times_above_24_hours()
    {
        var root = Directory.CreateTempSubdirectory("mybusapp-generator-test-");
        try
        {
            var gtfsPath = Path.Combine(root.FullName, "feed.zip");
            var outputPath = Path.Combine(root.FullName, "output");
            CreateGtfsZip(gtfsPath);

            new GtfsStaticDataGenerator().Generate(gtfsPath, outputPath);

            var linePath = Assert.Single(Directory.GetFiles(Path.Combine(outputPath, "lines"), "*.json"));
            using var lineDocument = JsonDocument.Parse(File.ReadAllText(linePath));
            var stopTimes = lineDocument.RootElement.GetProperty("stopTimes").EnumerateArray().ToList();
            Assert.Equal(2, stopTimes.Count);
            var stopTime = stopTimes[0];

            Assert.Equal(88200, stopTime.GetProperty("arrivalTimeSeconds").GetInt32());
            Assert.Equal(90900, stopTime.GetProperty("departureTimeSeconds").GetInt32());
            Assert.DoesNotContain("timeSeconds", stopTime.GetRawText(), StringComparison.Ordinal);

            using var manifestDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine(outputPath, "manifest.json")));
            Assert.Single(manifestDocument.RootElement.GetProperty("lines").EnumerateArray());
            Assert.Equal(2, manifestDocument.RootElement.GetProperty("version").GetInt32());
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void Generate_replaces_previous_lines_and_removes_obsolete_generated_files()
    {
        var root = Directory.CreateTempSubdirectory("gtfs-generator-replace-");
        try
        {
            var firstGtfsPath = Path.Combine(root.FullName, "first.zip");
            var secondGtfsPath = Path.Combine(root.FullName, "second.zip");
            var outputPath = Path.Combine(root.FullName, "output");
            CreateGtfsZip(firstGtfsPath);
            new GtfsStaticDataGenerator().Generate(firstGtfsPath, outputPath);

            var linesDirectory = Path.Combine(outputPath, "lines");
            using var firstManifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(outputPath, "manifest.json")));
            var previousFile = firstManifest.RootElement.GetProperty("lines")[0].GetProperty("file").GetString()!;
            var previousLinePath = Path.Combine(outputPath, previousFile.Replace('/', Path.DirectorySeparatorChar));
            var obsoleteLinePath = Path.Combine(linesDirectory, "999.0123456789abcdef.json");
            var unrelatedJsonPath = Path.Combine(linesDirectory, "notes.json");
            File.WriteAllText(obsoleteLinePath, "{}");
            File.WriteAllText(unrelatedJsonPath, "{}");

            CreateGtfsZip(secondGtfsPath, "715");
            new GtfsStaticDataGenerator().Generate(secondGtfsPath, outputPath);

            using var secondManifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(outputPath, "manifest.json")));
            var currentLine = Assert.Single(secondManifest.RootElement.GetProperty("lines").EnumerateArray());
            Assert.Equal("715", currentLine.GetProperty("number").GetString());
            Assert.True(File.Exists(Path.Combine(outputPath, currentLine.GetProperty("file").GetString()!.Replace('/', Path.DirectorySeparatorChar))));
            Assert.False(File.Exists(previousLinePath));
            Assert.False(File.Exists(obsoleteLinePath));
            Assert.True(File.Exists(unrelatedJsonPath));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void Generate_with_feed_without_routes_preserves_previous_output()
    {
        var root = Directory.CreateTempSubdirectory("gtfs-generator-empty-feed-");
        try
        {
            var validGtfsPath = Path.Combine(root.FullName, "valid.zip");
            var emptyGtfsPath = Path.Combine(root.FullName, "empty.zip");
            var outputPath = Path.Combine(root.FullName, "output");
            CreateGtfsZip(validGtfsPath);
            new GtfsStaticDataGenerator().Generate(validGtfsPath, outputPath);

            var manifestPath = Path.Combine(outputPath, "manifest.json");
            var originalManifest = File.ReadAllText(manifestPath);
            using var originalManifestDocument = JsonDocument.Parse(originalManifest);
            var originalLineFile = originalManifestDocument.RootElement.GetProperty("lines")[0].GetProperty("file").GetString()!;
            var originalLinePath = Path.Combine(outputPath, originalLineFile.Replace('/', Path.DirectorySeparatorChar));
            var originalLine = File.ReadAllText(originalLinePath);

            CreateZip(emptyGtfsPath,
                ("routes.txt", "route_id,route_short_name,route_long_name\n"),
                ("trips.txt", "route_id,service_id,trip_id,direction_id,trip_headsign\n"),
                ("stops.txt", "stop_id,stop_name,stop_desc\n"),
                ("stop_times.txt", "trip_id,arrival_time,departure_time,stop_id,stop_sequence\n"));

            var exception = Assert.Throws<InvalidDataException>(() =>
                new GtfsStaticDataGenerator().Generate(emptyGtfsPath, outputPath));

            Assert.Contains("no identifiable route lines", exception.Message, StringComparison.Ordinal);
            Assert.Equal(originalManifest, File.ReadAllText(manifestPath));
            Assert.Equal(originalLine, File.ReadAllText(originalLinePath));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void Generate_sanitizes_backslashes_in_line_filenames()
    {
        var root = Directory.CreateTempSubdirectory("gtfs-generator-path-separator-");
        try
        {
            var gtfsPath = Path.Combine(root.FullName, "feed.zip");
            var outputPath = Path.Combine(root.FullName, "output");
            CreateZip(gtfsPath,
                ("routes.txt", "route_id,route_short_name,route_long_name\nroute-1,a\\b,Test Route\n"),
                ("trips.txt", "route_id,service_id,trip_id,direction_id,trip_headsign\nroute-1,service-1,trip-1,0,Destination\n"),
                ("stops.txt", "stop_id,stop_name,stop_desc\nstop-1,Test Stop,Lisboa\n"),
                ("stop_times.txt", "trip_id,arrival_time,departure_time,stop_id,stop_sequence\ntrip-1,08:00:00,08:01:00,stop-1,1\n"));

            new GtfsStaticDataGenerator().Generate(gtfsPath, outputPath);

            using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(outputPath, "manifest.json")));
            var lineFile = Assert.Single(manifest.RootElement.GetProperty("lines").EnumerateArray())
                .GetProperty("file").GetString()!;
            Assert.DoesNotContain('\\', lineFile);
            Assert.True(File.Exists(Path.Combine(outputPath, lineFile.Replace('/', Path.DirectorySeparatorChar))));
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void Generate_groups_routes_with_the_same_short_name()
    {
        var root = Directory.CreateTempSubdirectory("gtfs-generator-grouping-");
        try
        {
            var gtfsPath = Path.Combine(root.FullName, "feed.zip");
            var outputPath = Path.Combine(root.FullName, "output");
            CreateZip(gtfsPath,
                ("routes.txt", "route_id,route_short_name,route_long_name\nroute-a,123,Route A\nroute-b,123,Route B\n"),
                ("trips.txt", "route_id,service_id,trip_id,direction_id,trip_headsign\nroute-a,service-1,trip-a,0,Destination A\nroute-b,service-1,trip-b,1,Destination B\n"),
                ("stops.txt", "stop_id,stop_name,stop_desc\nstop-a,Stop A,Lisboa\nstop-b,Stop B,Lisboa\n"),
                ("stop_times.txt", "trip_id,arrival_time,departure_time,stop_id,stop_sequence\ntrip-a,08:00:00,08:01:00,stop-a,1\ntrip-b,09:00:00,09:01:00,stop-b,1\n"),
                ("calendar.txt", "service_id,start_date,end_date,monday,tuesday,wednesday,thursday,friday,saturday,sunday\nservice-1,20260101,20261231,1,1,1,1,1,1,1\n"));

            new GtfsStaticDataGenerator().Generate(gtfsPath, outputPath);

            using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(outputPath, "manifest.json")));
            var line = Assert.Single(manifest.RootElement.GetProperty("lines").EnumerateArray());
            Assert.Equal("123", line.GetProperty("number").GetString());
            var linePath = Path.Combine(outputPath, line.GetProperty("file").GetString()!);
            using var lineDocument = JsonDocument.Parse(File.ReadAllText(linePath));
            Assert.Equal(2, lineDocument.RootElement.GetProperty("trips").GetArrayLength());
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void Generate_fails_when_route_short_name_is_empty()
    {
        var root = Directory.CreateTempSubdirectory("gtfs-generator-identity-");
        try
        {
            var gtfsPath = Path.Combine(root.FullName, "feed.zip");
            CreateZip(gtfsPath, ("routes.txt", "route_id,route_short_name,route_long_name\nroute-1,,Unnamed route\n"));

            var exception = Assert.Throws<InvalidDataException>(() => new GtfsStaticDataGenerator().Generate(gtfsPath, root.FullName));

            Assert.Contains("route_short_name", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            root.Delete(true);
        }
    }

    [Fact]
    public void Generate_fails_when_sanitized_filenames_collide()
    {
        var root = Directory.CreateTempSubdirectory("gtfs-generator-collision-");
        try
        {
            var gtfsPath = Path.Combine(root.FullName, "feed.zip");
            CreateZip(gtfsPath,
                ("routes.txt", "route_id,route_short_name,route_long_name\nroute-a,a/b,Route A\nroute-b,a_b,Route B\n"),
                ("trips.txt", "route_id,service_id,trip_id,direction_id,trip_headsign\nroute-a,service-1,trip-a,0,Destination A\nroute-b,service-1,trip-b,0,Destination B\n"),
                ("stops.txt", "stop_id,stop_name,stop_desc\nstop-a,Stop A,Lisboa\nstop-b,Stop B,Lisboa\n"),
                ("stop_times.txt", "trip_id,arrival_time,departure_time,stop_id,stop_sequence\ntrip-a,08:00:00,08:01:00,stop-a,1\ntrip-b,09:00:00,09:01:00,stop-b,1\n"));

            var exception = Assert.Throws<InvalidDataException>(() => new GtfsStaticDataGenerator().Generate(gtfsPath, root.FullName));

            Assert.Contains("collides", exception.Message, StringComparison.Ordinal);
        }
        finally
        {
            root.Delete(true);
        }
    }

    private static void CreateGtfsZip(string path, string routeNumber = "714")
    {
        var routeId = $"route-{routeNumber}";
        CreateZip(path,
            ("routes.txt", $"route_id,route_short_name,route_long_name\n{routeId},{routeNumber},Test Route\n"),
            ("trips.txt", $"route_id,service_id,trip_id,direction_id,trip_headsign\n{routeId},service-1,trip-1,0,Test Destination\n"),
            ("stops.txt", "stop_id,stop_name,stop_desc\nstop-1,Test Stop,Lisboa\nstop-2,Test Stop 2,Lisboa\n"),
            ("stop_times.txt", "trip_id,arrival_time,departure_time,stop_id,stop_sequence\ntrip-1,24:30:00,25:15:00,stop-1,1\ntrip-1,25:15:00,25:15:00,stop-2,2\n"),
            ("calendar.txt", "service_id,start_date,end_date,monday,tuesday,wednesday,thursday,friday,saturday,sunday\nservice-1,20260101,20261231,1,1,1,1,1,1,1\n"));
    }

    private static void CreateZip(string path, params (string Name, string Content)[] entries)
    {
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var entry in entries)
            AddEntry(archive, entry.Name, entry.Content);
    }

    private static void AddEntry(ZipArchive archive, string name, string content)
    {
        using var writer = new StreamWriter(archive.CreateEntry(name).Open());
        writer.Write(content);
    }
}