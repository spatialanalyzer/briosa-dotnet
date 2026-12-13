#pragma warning disable CA2000 // The client owns its disposable test doubles.

using Google.Protobuf;
using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

public sealed partial class ClientContractTests
{
    private static readonly CollectionItemName RelationshipInput = new()
    {
        CollectionName = "C",
        ItemName = "R",
        ItemType = ItemType.Relationship
    };

    private static readonly PointName InputPoint = new() { CollectionName = "C", GroupName = "G", TargetName = "P" };
    private static readonly CollectionObjectName InputCloud = new()
    {
        CollectionName = "C",
        ObjectName = "Cloud",
        ObjectType = ObjectType.Cloud
    };

    [Theory]
    [InlineData("individual_points")]
    [InlineData("point_groups")]
    [InlineData("point_clouds")]
    [InlineData("objects")]
    public async Task RelationshipUpdateSendsOnlyTheNamedList(string field)
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        switch (field)
        {
            case "individual_points":
                await client.SetRelationshipAssociatedDataAsync(RelationshipInput, individualPoints: [InputPoint]);
                break;
            case "point_groups":
                var group = InputCloud with { ObjectName = "G", ObjectType = ObjectType.PointGroup };
                await client.SetRelationshipAssociatedDataAsync(RelationshipInput, pointGroups: [group]);
                break;
            case "point_clouds":
                await client.SetRelationshipAssociatedDataAsync(RelationshipInput, pointClouds: [InputCloud]);
                break;
            case "objects":
                var plane = InputCloud with { ObjectName = "Plane", ObjectType = ObjectType.Plane };
                await client.SetRelationshipAssociatedDataAsync(RelationshipInput, objects: [plane]);
                break;
        }

        var request = ReadUpdate(transport);
        Assert.Equal("R", request.RelationshipName.ItemName);
        Assert.True(request.HasIgnoreEmptyArguments);
        Assert.True(request.IgnoreEmptyArguments);
        Assert.Equal(field == "individual_points" ? 1 : null, request.IndividualPoints?.Values.Count);
        Assert.Equal(field == "point_groups" ? 1 : null, request.PointGroups?.Values.Count);
        Assert.Equal(field == "point_clouds" ? 1 : null, request.PointClouds?.Values.Count);
        Assert.Equal(field == "objects" ? 1 : null, request.Objects?.Values.Count);
    }

    [Fact]
    public async Task RelationshipUpdatesDistinguishMissingAndEmptyLists()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();

        await client.SetRelationshipAssociatedDataAsync(RelationshipInput);
        var absent = ReadUpdate(transport);
        Assert.Null(absent.IndividualPoints);
        Assert.Null(absent.PointGroups);
        Assert.Null(absent.PointClouds);
        Assert.Null(absent.Objects);

        await client.SetRelationshipAssociatedDataAsync(RelationshipInput, null, null, null, null);
        Assert.Equal(absent, ReadUpdate(transport));

        await client.SetRelationshipAssociatedDataAsync(RelationshipInput, [], [], [], []);
        var empty = ReadUpdate(transport);
        Assert.Empty(empty.IndividualPoints.Values);
        Assert.Empty(empty.PointGroups.Values);
        Assert.Empty(empty.PointClouds.Values);
        Assert.Empty(empty.Objects.Values);
    }

    [Fact]
    public async Task RelationshipUpdatesKeepExistingPositionalCalls()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var group = InputCloud with { ObjectName = "G", ObjectType = ObjectType.PointGroup };
        var plane = InputCloud with { ObjectName = "Plane", ObjectType = ObjectType.Plane };
        var completions = new List<MpCompletion>();
        await client.SetRelationshipAssociatedDataAsync(
            RelationshipInput, [InputPoint], [group], [InputCloud], [plane], false, completions.Add, CancellationToken.None);

        var request = ReadUpdate(transport);
        Assert.Equal("P", Assert.Single(request.IndividualPoints.Values).TargetName);
        Assert.Equal("G", Assert.Single(request.PointGroups.Values).ObjectName);
        Assert.Equal("Cloud", Assert.Single(request.PointClouds.Values).ObjectName);
        Assert.Equal("Plane", Assert.Single(request.Objects.Values).ObjectName);
        Assert.True(request.HasIgnoreEmptyArguments);
        Assert.False(request.IgnoreEmptyArguments);
        Assert.Single(completions);
    }

    private static Transport.SetRelationshipAssociatedDataRequest ReadUpdate(FakeTransport transport)
    {
        var request = Assert.IsType<Transport.SetRelationshipAssociatedDataRequest>(transport.LastOperationRequest);
        return Transport.SetRelationshipAssociatedDataRequest.Parser.ParseFrom(request.ToByteArray());
    }

    [Fact]
    public async Task ExtractionKeepsSeedsAndSendsOnlySuppliedBoundingPoints()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        await client.ExtractGeometryFromPointCloudsAsync(RelationshipInput, InputCloud, [InputPoint], GeometryType.Plane);
        var omitted = ReadExtraction();
        Assert.Null(omitted.BoundingPoints);
        Assert.Equal("P", Assert.Single(omitted.SeedPoints).TargetName);
        Assert.True(omitted.HasGeometryType);

        await client.ExtractGeometryFromPointCloudsAsync(RelationshipInput, InputCloud, [InputPoint], GeometryType.Plane, null);
        Assert.Equal(omitted, ReadExtraction());

        await client.ExtractGeometryFromPointCloudsAsync(RelationshipInput, InputCloud, [InputPoint], GeometryType.Plane, []);
        Assert.Empty(ReadExtraction().BoundingPoints.Values);

        var completions = new List<MpCompletion>();
        await client.ExtractGeometryFromPointCloudsAsync(
            RelationshipInput, InputCloud, [InputPoint], GeometryType.Plane, [InputPoint with { TargetName = "B" }],
            0.2, true, 17, completions.Add, CancellationToken.None);
        var supplied = ReadExtraction();
        Assert.Equal("B", Assert.Single(supplied.BoundingPoints.Values).TargetName);
        Assert.Equal(0.2, supplied.Tolerance);
        Assert.True(supplied.ReverseNormal);
        Assert.Equal(17, supplied.PlanarPointCount);
        Assert.Single(completions);

        Transport.ExtractGeometryFromPointCloudsRequest ReadExtraction()
        {
            var request = Assert.IsType<Transport.ExtractGeometryFromPointCloudsRequest>(transport.LastOperationRequest);
            return Transport.ExtractGeometryFromPointCloudsRequest.Parser.ParseFrom(request.ToByteArray());
        }
    }
}
