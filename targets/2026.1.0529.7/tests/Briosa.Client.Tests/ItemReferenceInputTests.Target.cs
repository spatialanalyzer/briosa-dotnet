using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

public sealed partial class ItemReferenceInputTests
{
    // SA 2026 adds the enhanced cloud, object type 5 and item type 10.
    private static bool HasEnhancedCloud => true;

    // SA 2026 adds the vector group prefix to both auto vector methods.
    private static Dictionary<string, Call> TargetCalls => new()
    {
        ["SetGeomRelationshipAutoVectorsNominalAvn"] = Relationship(
            (c, r) => c.SetGeomRelationshipAutoVectorsNominalAvnAsync(
                r[0], true, PointFilterInputType.NominalCardinalPoints, true, "AVN"),
            r => new Transport.SetGeomRelationshipAutoVectorsNominalAvnRequest
            {
                RelationshipItem = r[0],
                CreateAutoVectorsAvn = true,
                PointsType = Transport.PointFilterInputType.NominalCardinalPoints,
                UseVectorGroupCustomPrefix = true,
                VectorGroupCustomPrefix = "AVN",
            }),
        ["SetRelationshipAutoVectorsFitAvf"] = Relationship(
            (c, r) => c.SetRelationshipAutoVectorsFitAvfAsync(r[0], true, true, "AVF"),
            r => new Transport.SetRelationshipAutoVectorsFitAvfRequest
            {
                RelationshipItem = r[0],
                CreateAutoVectorsAvf = true,
                UseVectorGroupCustomPrefix = true,
                VectorGroupCustomPrefix = "AVF",
            }),
    };
}
