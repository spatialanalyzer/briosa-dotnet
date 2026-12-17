using Transport = Briosa.Client.Transport;

namespace Briosa.Client.Tests;

public sealed partial class ItemReferenceInputTests
{
    // SA 2024 has no enhanced cloud, so object type 5 and item type 10 are unused.
    private static bool HasEnhancedCloud => false;

    // SA 2024 has no vector group prefix on either auto vector method.
    private static Dictionary<string, Call> TargetCalls => new()
    {
        ["SetGeomRelationshipAutoVectorsNominalAvn"] = Relationship(
            (c, r) => c.SetGeomRelationshipAutoVectorsNominalAvnAsync(
                r[0], true, PointFilterInputType.NominalCardinalPoints),
            r => new Transport.SetGeomRelationshipAutoVectorsNominalAvnRequest
            {
                RelationshipItem = r[0],
                CreateAutoVectorsAvn = true,
                PointsType = Transport.PointFilterInputType.NominalCardinalPoints,
            }),
        ["SetRelationshipAutoVectorsFitAvf"] = Relationship(
            (c, r) => c.SetRelationshipAutoVectorsFitAvfAsync(r[0], true),
            r => new Transport.SetRelationshipAutoVectorsFitAvfRequest
            {
                RelationshipItem = r[0],
                CreateAutoVectorsAvf = true,
            }),
    };
}
