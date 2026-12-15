#pragma warning disable CA2000 // Test doubles are disposed through the client session under test.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

// The nested request values whose members Server 0.14.0 requires with protobuf
// presence (spatialanalyzer/briosa#561, briosa-dotnet#79). The server cannot
// tell an ID that the caller left out from a zero that the client wrote, so the
// machine ID is required in C# as the instrument ID is. A supplied zero, false
// or unit scale is a value: each test reads it back from the serialized request.
public sealed partial class ClientContractTests
{
    [Theory]
    [InlineData(typeof(CollectionMachineId), nameof(CollectionMachineId.CollectionName), typeof(string))]
    [InlineData(typeof(CollectionMachineId), nameof(CollectionMachineId.MachineId), typeof(int))]
    [InlineData(typeof(CollectionInstrumentId), nameof(CollectionInstrumentId.CollectionName), typeof(string))]
    [InlineData(typeof(CollectionInstrumentId), nameof(CollectionInstrumentId.InstrumentId), typeof(int))]
    [InlineData(typeof(WorldTransform), nameof(WorldTransform.Transform), typeof(Transform))]
    [InlineData(typeof(WorldTransform), nameof(WorldTransform.ScaleFactor), typeof(double))]
    public void ReferenceAndWorldTransformMembersAreRequiredWithNoDefault(
        Type type,
        string memberName,
        Type memberType)
    {
        ArgumentNullException.ThrowIfNull(type);
        var property = type.GetProperty(memberName)!;

        Assert.True(
            property.IsDefined(typeof(RequiredMemberAttribute), false),
            $"{type.Name}.{memberName} is not required.");
        // A plain value, not a nullable one: 0 is an ID like any other.
        Assert.Equal(memberType, property.PropertyType);
        Assert.False(type.GetConstructor(Type.EmptyTypes)!
            .IsDefined(typeof(SetsRequiredMembersAttribute), false));
    }

    // System.Text.Json with its default options honors required members, so a
    // machine reference read from JSON without its ID no longer becomes machine 0.
    [Theory]
    [InlineData(typeof(CollectionMachineId), nameof(CollectionMachineId.MachineId))]
    [InlineData(typeof(CollectionInstrumentId), nameof(CollectionInstrumentId.InstrumentId))]
    public void DefaultJsonRejectsAReferenceWithoutItsId(Type type, string idName)
    {
        ArgumentNullException.ThrowIfNull(type);

        var failure = Assert.Throws<JsonException>(
            () => JsonSerializer.Deserialize("""{"CollectionName":"Robots"}""", type));

        Assert.Contains(idName, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultJsonKeepsAnExplicitZeroMachineIdAndTheSameShape()
    {
        const string Json = """{"CollectionName":"Robots","MachineId":0}""";

        var machine = JsonSerializer.Deserialize<CollectionMachineId>(Json);

        Assert.Equal(new CollectionMachineId { CollectionName = "Robots", MachineId = 0 }, machine);
        Assert.Equal(Json, JsonSerializer.Serialize(machine));
    }

    // Every operation that takes a machine reference sends the ID it was given,
    // with presence. There is no positivity rule: 0 and -1 are sent like 7.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(7)]
    public async Task EveryMachineOperationSendsTheGivenMachineIdWithPresence(int machineId)
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var machineRpcs = OperationServices()
            .SelectMany(service => service.Methods)
            .Where(rpc => rpc.InputType.Fields.InFieldNumberOrder().Any(IsMachineReference))
            .Select(rpc => rpc.Name + "Async")
            .ToHashSet(StringComparer.Ordinal);
        var facades = FacadeTargets(client)
            .Where(item => item.Method.GetParameters()
                .Any(parameter => parameter.ParameterType == typeof(CollectionMachineId)))
            .ToArray();
        var given = new CollectionMachineId { CollectionName = "Robots", MachineId = machineId };
        var expected = new Transport.CollectionMachineId { CollectionName = "Robots", MachineId = machineId };

        Assert.Equal(23, machineRpcs.Count);
        Assert.Equal(
            machineRpcs.Order(StringComparer.Ordinal),
            facades.Select(item => item.Method.Name).Distinct().Order(StringComparer.Ordinal));
        foreach (var (target, method) in facades)
        {
            var parameter = Assert.Single(
                method.GetParameters(),
                item => item.ParameterType == typeof(CollectionMachineId));

            var sent = OnTheWire(await InvokeAsync(transport, target, method, (parameter.Name!, given)));

            var field = Assert.Single(sent.Descriptor.Fields.InFieldNumberOrder(), IsMachineReference);
            var machine = Assert.IsType<Transport.CollectionMachineId>(field.Accessor.GetValue(sent));
            Assert.True(machine.HasMachineId, $"{method.Name} sent no machine_id.");
            Assert.Equal(machineId, machine.MachineId);
            Assert.Equal(expected.ToByteString(), machine.ToByteString());
        }
    }

    [Fact]
    public async Task ZeroInstrumentIdIsSentWithPresenceAloneAndInAList()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var zero = new CollectionInstrumentId { CollectionName = "Inspection", InstrumentId = 0 };
        var other = zero with { CollectionName = "Other" };

        var (target, method) = Facade(client, nameof(BriosaInstrumentOperations.GetInstrumentTransformAsync));
        var single = Assert.IsType<Transport.GetInstrumentTransformRequest>(
            OnTheWire(await InvokeAsync(transport, target, method, ("instrument", zero))));
        (target, method) = Facade(client, nameof(BriosaInstrumentOperations.LocateInstrumentsUsmnAsync));
        var list = Assert.IsType<Transport.LocateInstrumentsUsmnRequest>(OnTheWire(await InvokeAsync(
            transport,
            target,
            method,
            ("instruments", new[] { zero, other }))));

        AssertZeroInstrument("Inspection", single.Instrument);
        Assert.Collection(
            list.Instruments,
            instrument => AssertZeroInstrument("Inspection", instrument),
            instrument => AssertZeroInstrument("Other", instrument));
    }

    [Fact]
    public async Task ZeroVectorIsSentWithEveryCoordinatePresent()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();

        await client.ConstructionOperations.ConstructPointInWorkingCoordinatesAsync(
            SamplePoint(),
            new Vector { X = 0, Y = 0, Z = 0 });

        var sent = Assert.IsType<Transport.ConstructPointInWorkingCoordinatesRequest>(
            OnTheWire(transport.LastOperationRequest!));
        AssertZeroVector(sent.WorkingCoordinates);
    }

    // The segment's center of gravity and the 22 scalar link parameters, all
    // given as zero or false, with machine 0: nothing is dropped or filled in.
    [Fact]
    public async Task ZeroModelLinkParametersAndSegmentCenterOfGravityAreSentWithPresence()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var configuration = new RobotModelLinkConfiguration
        {
            LinkType = RobotModelLinkType.Dh,
            DhAlphaComponent = 0,
            DhAComponent = 0,
            DhDComponent = 0,
            DhThetaComponent = 0,
            DhXAxisDeflectionFactor = 0,
            DhYAxisDeflectionFactor = 0,
            DhZAxisDeflectionFactor = 0,
            SixDofXComponent = 0,
            SixDofYComponent = 0,
            SixDofZComponent = 0,
            SixDofRxComponent = 0,
            SixDofRyComponent = 0,
            SixDofRzComponent = 0,
            ActiveJointComponent = RobotActiveJointComponent.None,
            EncoderOffsetValue = 0,
            MinimumEncoderLimit = 0,
            MaximumEncoderLimit = 0,
            EncoderSenseNegative = false,
            IncludeAdditionalEncoder = false,
            AdditionalEncoderIndexOffset = 0,
            AdditionalEncoderSenseNegative = false,
            SegmentOriginMassKg = 0,
            SegmentCgMassKg = 0,
            SegmentCgInSegment = new Vector(0, 0, 0),
        };

        await client.RobotOperations.SetRobotMachineModelLinkParametersAsync(
            new CollectionMachineId { CollectionName = "Robots", MachineId = 0 },
            "Link 1",
            configuration);

        var sent = Assert.IsType<Transport.SetRobotMachineModelLinkParametersRequest>(
            OnTheWire(transport.LastOperationRequest!));
        AssertZeroVector(sent.SegmentCgInSegment);
        Assert.True(sent.MachineId.HasMachineId);
        Assert.Equal(0, sent.MachineId.MachineId);
        Assert.Equal(Transport.RobotModelLinkType.Dh, sent.LinkType);
        Assert.Equal(Transport.RobotActiveJointComponent.None, sent.ActiveJointComponent);
        var scalars = Transport.SetRobotMachineModelLinkParametersRequest.Descriptor.Fields.InFieldNumberOrder()
            .Where(field => field.FieldType is FieldType.Double or FieldType.Bool or FieldType.Int32)
            .ToArray();
        Assert.Equal(22, scalars.Length);
        Assert.All(scalars, field => AssertPresentZero(sent, field));
    }

    [Fact]
    public async Task ZeroAndFalseProximitySettingsAreSentWithPresence()
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();
        var settings = new FilterProximitySettings
        {
            SurfaceInclusionProximity = 0,
            EdgeExclusionProximity = 0,
            PlanarInclusionProximity = 0,
            PlanarExclusionProximity = 0,
            RadialInclusionProximity = 0,
            GeometryExtractionTolerance = 0,
            SurfaceProximityMode = OffsetDirectionType.Both,
            PlanarProximityMode = OffsetDirectionType.PositiveOnly,
            RadialProximityMode = OffsetDirectionType.NegativeOnly,
            ProjectToPlane = false,
            AssertPlaneBoundaries = false,
        };

        await client.AutoFilterCloudsToNominalGeometry3DAsync(
            [new CollectionItemName { CollectionName = "Inspection", ItemName = "R1", ItemType = ItemType.Relationship }],
            [new CollectionObjectName { CollectionName = "Clouds", ObjectName = "Scan 1", ObjectType = ObjectType.Cloud }],
            settings);

        var request = Assert.IsType<Transport.AutoFilterCloudsToNominalGeometry3DRequest>(
            OnTheWire(transport.LastOperationRequest!));
        var sent = request.FilterProximitySettings3D;
        var members = Transport.FilterProximitySettings.Descriptor.Fields.InFieldNumberOrder();
        Assert.Equal(11, members.Count);
        Assert.All(
            members.Where(field => field.FieldType is FieldType.Double or FieldType.Bool),
            field => AssertPresentZero(sent, field));
        Assert.True(sent.HasSurfaceProximityMode && sent.HasPlanarProximityMode && sent.HasRadialProximityMode);
        Assert.Equal(
            (Transport.OffsetDirectionType.Both,
                Transport.OffsetDirectionType.PositiveOnly,
                Transport.OffsetDirectionType.NegativeOnly),
            (sent.SurfaceProximityMode, sent.PlanarProximityMode, sent.RadialProximityMode));
        // The optional thinning settings the caller left out stay absent.
        Assert.Null(request.CloudThinningSettings);
    }

    // The client sends the scale it was given: a unit scale is written as 1.0
    // because the caller said so, and another scale is not replaced by it.
    [Theory]
    [InlineData(1.0)]
    [InlineData(2.5)]
    public async Task WorldTransformScaleIsSentAsGiven(double scaleFactor)
    {
        var transport = new FakeTransport();
        await using var client = CreateClient(new FakeServerLauncher(), transport);
        await client.StartAsync();

        await client.TransformObjectsByDeltaWorldTransformOperatorAsync(
            [new CollectionObjectName { CollectionName = "C", ObjectName = "Plane 1", ObjectType = ObjectType.Plane }],
            new WorldTransform { Transform = Transform.Identity, ScaleFactor = scaleFactor });

        var sent = Assert.IsType<Transport.TransformObjectsByDeltaWorldTransformOperatorRequest>(
            OnTheWire(transport.LastOperationRequest!)).DeltaTransform;
        Assert.True(sent.HasScaleFactor);
        Assert.Equal(scaleFactor, sent.ScaleFactor);
        Assert.Equal(Transform.Identity.Values, sent.Transform.Values);
    }

    // The request as the server parses it: a member has presence here only when
    // the client wrote it.
    private static IMessage OnTheWire(IMessage request) =>
        request.Descriptor.Parser.ParseFrom(request.ToByteArray());

    private static bool IsMachineReference(FieldDescriptor field) =>
        field.FieldType == FieldType.Message &&
        field.MessageType == Transport.CollectionMachineId.Descriptor;

    private static void AssertZeroInstrument(string collectionName, Transport.CollectionInstrumentId instrument)
    {
        Assert.True(instrument.HasInstrumentId);
        Assert.Equal(0, instrument.InstrumentId);
        Assert.Equal(
            new Transport.CollectionInstrumentId { CollectionName = collectionName, InstrumentId = 0 }.ToByteString(),
            instrument.ToByteString());
    }

    private static void AssertZeroVector(Transport.Vector vector)
    {
        Assert.True(vector.HasX && vector.HasY && vector.HasZ);
        Assert.Equal((0d, 0d, 0d), (vector.X, vector.Y, vector.Z));
        Assert.Equal(new Transport.Vector { X = 0, Y = 0, Z = 0 }.ToByteString(), vector.ToByteString());
    }

    private static void AssertPresentZero(IMessage message, FieldDescriptor field)
    {
        Assert.True(field.HasPresence, $"{field.Name} has no presence.");
        Assert.True(field.Accessor.HasValue(message), $"{field.Name} is absent.");
        object zero = field.FieldType switch
        {
            FieldType.Double => 0d,
            FieldType.Bool => false,
            _ => 0,
        };
        Assert.Equal(zero, field.Accessor.GetValue(message));
    }
}
