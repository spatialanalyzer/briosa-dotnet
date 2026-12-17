using Google.Protobuf;
using Grpc.Core;

namespace Briosa;

public sealed partial class BriosaClient
{
    internal Task<TResult> InvokeOperationAsync<TResult>(
        string service,
        string rpc,
        IMessage request,
        MessageParser responseParser,
        Action<MpCompletion>? onMpCompletion,
        CancellationToken cancellationToken) =>
        InvokeOperationAsync(
            service, rpc, request, responseParser,
            OperationProtocolMapper.MapResponse<TResult>, onMpCompletion, cancellationToken);

    internal async Task<TResult> InvokeOperationAsync<TResult>(
        string service,
        string rpc,
        IMessage request,
        MessageParser responseParser,
        Func<IMessage, TResult> mapResponse,
        Action<MpCompletion>? onMpCompletion,
        CancellationToken cancellationToken)
    {
        ClientSession session;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ThrowIfDisposed();
            if (_startTask is not null)
            {
                throw new BriosaLifecycleException("client-start-in-progress");
            }

            session = RequireStartedSession();
            if (!session.TryEnterCommand())
            {
                throw new BriosaLifecycleException("mp-command-admission-closed");
            }
        }
        finally
        {
            _gate.Release();
        }

        try
        {
            IMessage response;
            try
            {
                response = await session.Transport.InvokeOperationAsync(
                        service,
                        rpc,
                        request,
                        responseParser,
                        _options.CommandTimeout,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (RpcException exception)
            {
                throw ProtocolMapping.MapRpcException(exception, cancellationToken);
            }

            // Observe the validated completion before mapping outputs, even if mapping fails.
            var completion = ProtocolMapping.MapMpCompletion(response);
            onMpCompletion?.Invoke(completion);
            return mapResponse(response);
        }
        finally
        {
            session.ExitCommand();
        }
    }

    internal async Task InvokeOperationAsync(
        string service,
        string rpc,
        IMessage request,
        MessageParser responseParser,
        Action<MpCompletion>? onMpCompletion,
        CancellationToken cancellationToken)
    {
        _ = await InvokeOperationAsync<NoOperationResult>(
                service,
                rpc,
                request,
                responseParser,
                onMpCompletion,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private sealed class NoOperationResult;
}
