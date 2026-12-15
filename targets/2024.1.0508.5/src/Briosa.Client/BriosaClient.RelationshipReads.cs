using Transport = Briosa.Client.Transport;

namespace Briosa;

/// <summary>Relationship data with one retrieval record per output, in MP order.</summary>
public sealed record RelationshipAssociatedDataWithRetrievals
{
    /// <summary>Gets the retrieved relationship type.</summary>
    public required string RelationshipType { get; init; }

    /// <summary>Gets the individual points in the order returned, including duplicates.</summary>
    public required IReadOnlyList<PointName> IndividualPoints { get; init; }

    /// <summary>Gets the retrieved point groups, or null if the getter refused the list.</summary>
    public required IReadOnlyList<CollectionObjectName>? PointGroups { get; init; }

    /// <summary>Gets the retrieved point clouds, or null if the getter refused the list.</summary>
    public required IReadOnlyList<CollectionObjectName>? PointClouds { get; init; }

    /// <summary>Gets the retrieved objects, or null if the getter refused the list.</summary>
    public required IReadOnlyList<CollectionObjectName>? Objects { get; init; }

    /// <summary>Gets all five field names, retrieval states and optional diagnostic codes.</summary>
    public required IReadOnlyList<OutputRetrieval> OutputRetrievals { get; init; }
}

public sealed partial class BriosaClient
{
    /// <summary>Reads relationship data and reports how each output was retrieved.</summary>
    /// <remarks>
    /// Pass <c>allowPartialResults: true</c> to accept the reviewed MP code 2 result
    /// with three refused lists. A retrieved empty list stays empty. MP code 4 still
    /// requires every output. Client 0.7.0 rejects Server 0.13.1 and earlier
    /// during installation selection or discovery, before sending this call.
    /// </remarks>
    public Task<RelationshipAssociatedDataWithRetrievals> GetRelationshipAssociatedDataWithRetrievalsAsync(
        CollectionItemName relationshipName,
        bool allowPartialResults,
        Action<MpCompletion>? onMpCompletion = null,
        CancellationToken cancellationToken = default) =>
        ReadRelationshipDataAsync(
            relationshipName,
            allowPartialResults,
            static (data, rows) => new RelationshipAssociatedDataWithRetrievals
            {
                RelationshipType = data.RelationshipType,
                IndividualPoints = data.IndividualPoints,
                PointGroups = rows[2].State == OutputRetrievalState.Retrieved ? data.PointGroups : null,
                PointClouds = rows[3].State == OutputRetrievalState.Retrieved ? data.PointClouds : null,
                Objects = rows[4].State == OutputRetrievalState.Retrieved ? data.Objects : null,
                OutputRetrievals = rows,
            },
            onMpCompletion,
            cancellationToken);

    private Task<TResult> ReadRelationshipDataAsync<TResult>(
        CollectionItemName relationshipName,
        bool? allowPartialResults,
        Func<RelationshipAssociatedData, IReadOnlyList<OutputRetrieval>, TResult> project,
        Action<MpCompletion>? onMpCompletion,
        CancellationToken cancellationToken)
    {
        var request = OperationProtocolMapper.BuildRequest(
            new Transport.GetRelationshipAssociatedDataRequest(),
            new Dictionary<string, object?>
            {
                ["relationship_name"] = relationshipName,
                ["allow_partial_results"] = allowPartialResults,
            });
        return InvokeOperationAsync(
            "briosa.RelationshipOperations",
            "GetRelationshipAssociatedData",
            request,
            Transport.GetRelationshipAssociatedDataResult.Parser,
            response =>
            {
                if (response is not Transport.GetRelationshipAssociatedDataResult result)
                {
                    throw new BriosaProtocolException("relationship-result-invalid");
                }

                var data = OperationProtocolMapper.MapResponse<RelationshipAssociatedData>(result);
                var execution = ProtocolMapping.MapMpExecution(result.Execution);
                ValidateRelationshipOutputs(data, execution, request.AllowPartialResults);
                return project(data, execution.OutputRetrievals);
            },
            onMpCompletion,
            cancellationToken);
    }

    private static void ValidateRelationshipOutputs(
        RelationshipAssociatedData data,
        MpExecutionDetails execution,
        bool allowPartialResults)
    {
        var rows = execution.OutputRetrievals;
        if (rows is not [
            { FieldName: "relationship_type" },
            { FieldName: "individual_points" },
            { FieldName: "point_groups" },
            { FieldName: "point_clouds" },
            { FieldName: "objects" }])
        {
            throw new BriosaProtocolException("relationship-outputs-invalid");
        }

        if (rows.All(Retrieved))
        {
            return;
        }

        if (!allowPartialResults || execution.MpResultCode != 2 ||
            !Retrieved(rows[0]) || !Retrieved(rows[1]) || data.IndividualPoints.Count == 0 ||
            string.IsNullOrWhiteSpace(data.RelationshipType) ||
            data.IndividualPoints.Any(point => string.IsNullOrWhiteSpace(point.TargetName)) ||
            !Refused(rows[2]) || !Refused(rows[3]) || !Refused(rows[4]) ||
            data.PointGroups.Count != 0 || data.PointClouds.Count != 0 || data.Objects.Count != 0)
        {
            throw new BriosaProtocolException("relationship-outputs-invalid");
        }

        static bool Retrieved(OutputRetrieval row) =>
            row is { State: OutputRetrievalState.Retrieved, DiagnosticCode: null };

        static bool Refused(OutputRetrieval row) =>
            row is { State: OutputRetrievalState.Failed, DiagnosticCode: "sdk-output-getter-refused" };
    }
}
