#pragma warning disable CA2000 // The client disposes the test server and transport.
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Google.Protobuf;
using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

public sealed partial class ClientContractTests
{
    [Fact]
    public void VectorRequiresEachCoordinateAndSupportsBothCompleteForms()
    {
        var initialized = new Vector { X = 0, Y = 1.5, Z = -2 };
        Assert.Equal(new Vector(0, 1.5, -2), initialized);
        foreach (var coordinate in new[] { nameof(Vector.X), nameof(Vector.Y), nameof(Vector.Z) })
        {
            Assert.True(typeof(Vector).GetProperty(coordinate)!.IsDefined(typeof(RequiredMemberAttribute), false));
        }

        Assert.False(typeof(Vector).GetConstructor(Type.EmptyTypes)!.IsDefined(typeof(SetsRequiredMembersAttribute), false));
        Assert.True(typeof(Vector).GetConstructor([typeof(double), typeof(double), typeof(double)])!
            .IsDefined(typeof(SetsRequiredMembersAttribute), false));
    }

    [Fact]
    public async Task OptionalVectorGroupSuffixDistinguishesOmittedAndEmpty()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var group = new CollectionObjectName { CollectionName = "C", ObjectName = "V", ObjectType = ObjectType.VectorGroup };
        Transport.ConstructPointGroupsFromVectorGroupsRequest Request() =>
            Transport.ConstructPointGroupsFromVectorGroupsRequest.Parser.ParseFrom(transport.LastOperationRequest!.ToByteArray());

        await client.ConstructionOperations.ConstructPointGroupsFromVectorGroupsAsync([group]);
        Assert.False(Request().HasOptionalGroupNameSuffix);
        await client.ConstructionOperations.ConstructPointGroupsFromVectorGroupsAsync([group], null);
        Assert.False(Request().HasOptionalGroupNameSuffix);
        foreach (var suffix in new[] { "", "-A" })
        {
            await client.ConstructionOperations.ConstructPointGroupsFromVectorGroupsAsync([group], suffix);
            Assert.True(Request().HasOptionalGroupNameSuffix);
            Assert.Equal(suffix, Request().OptionalGroupNameSuffix);
        }
    }

    [Fact]
    public async Task OptionalPointSuffixDistinguishesOmittedAndEmpty()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var axis = new CollectionObjectName { CollectionName = "C", ObjectName = "Axis", ObjectType = ObjectType.Any };
        var surface = axis with { ObjectName = "S", ObjectType = ObjectType.Surface };
        var group = axis with { ObjectName = "P", ObjectType = ObjectType.PointGroup };
        var operations = client.ConstructionOperations;
        Transport.ConstructPointsAtIntersectionOfPrincipalObjectAxesAndSurfacesRequest Request() =>
            Transport.ConstructPointsAtIntersectionOfPrincipalObjectAxesAndSurfacesRequest.Parser
                .ParseFrom(transport.LastOperationRequest!.ToByteArray());

        await operations.ConstructPointsAtIntersectionOfPrincipalObjectAxesAndSurfacesAsync([axis], [surface], group);
        Assert.False(Request().HasPointSuffix);
        await operations.ConstructPointsAtIntersectionOfPrincipalObjectAxesAndSurfacesAsync([axis], [surface], group, null);
        Assert.False(Request().HasPointSuffix);
        foreach (var suffix in new[] { "", "-B" })
        {
            await operations.ConstructPointsAtIntersectionOfPrincipalObjectAxesAndSurfacesAsync([axis], [surface], group, suffix);
            Assert.True(Request().HasPointSuffix);
            Assert.Equal(suffix, Request().PointSuffix);
        }
    }

    [Fact]
    public async Task OptionalPictureScalePreservesZeroAndThePreviousDefault()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var view = new CollectionItemName { CollectionName = "C", ItemName = "View", ItemType = ItemType.CalloutView };
        var picture = view with { ItemName = "Picture", ItemType = ItemType.Picture };
        Transport.CreatePictureCalloutRequest Request() =>
            Transport.CreatePictureCalloutRequest.Parser.ParseFrom(transport.LastOperationRequest!.ToByteArray());

        await client.ConstructionOperations.CreatePictureCalloutAsync(view, picture);
        Assert.False(Request().HasScaleImagePercent);
        await client.ConstructionOperations.CreatePictureCalloutAsync(view, picture, scaleImagePercent: null);
        Assert.False(Request().HasScaleImagePercent);
        Assert.Equal(0.4, Request().ViewXPosition);
        Assert.Equal(0.6, Request().ViewYPosition);
        foreach (var percent in new[] { 0, 100, 75 })
        {
            await client.ConstructionOperations.CreatePictureCalloutAsync(view, picture, scaleImagePercent: percent);
            Assert.True(Request().HasScaleImagePercent);
            Assert.Equal(percent, Request().ScaleImagePercent);
        }
    }

    [Fact]
    public async Task OptionalCalibrationSelectorsAreIndependent()
    {
        var transport = new FakeTransport
        {
            OperationResponse = new Transport.LrApdisActivateMcmCalibrationResult { ActiveMcmName = "Active" },
        };
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var instrument = new CollectionInstrumentId { CollectionName = "C", InstrumentId = 1 };
        var operations = client.InstrumentOperations;
        await operations.LrApdisActivateMcmCalibrationAsync(instrument);
        AssertRequest(null, null);
        await operations.LrApdisActivateMcmCalibrationAsync(instrument, null, null);
        AssertRequest(null, null);
        await operations.LrApdisActivateMcmCalibrationAsync(instrument, calibrationName: "");
        AssertRequest("", null);
        await operations.LrApdisActivateMcmCalibrationAsync(instrument, calibrationId: -1);
        AssertRequest(null, -1);
        await operations.LrApdisActivateMcmCalibrationAsync(instrument, "A", 0);
        AssertRequest("A", 0);
        await operations.LrApdisActivateMcmCalibrationAsync(instrument, "", 7);
        AssertRequest("", 7);

        void AssertRequest(string? name, int? id)
        {
            var request = Transport.LrApdisActivateMcmCalibrationRequest.Parser
                .ParseFrom(transport.LastOperationRequest!.ToByteArray());
            Assert.Equal(name is not null, request.HasCalibrationName);
            Assert.Equal(id is not null, request.HasCalibrationId);
            Assert.Equal(name, request.HasCalibrationName ? request.CalibrationName : null);
            Assert.Equal(id, request.HasCalibrationId ? request.CalibrationId : null);
        }
    }
}
