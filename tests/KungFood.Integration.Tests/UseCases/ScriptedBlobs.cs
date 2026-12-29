using System.Collections.Concurrent;
using KungFood.Domain.Blobs;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.UseCases;

/// <summary>
/// The blob store of the use-case system: the real one, with a record of what each household holds and failures a test may switch on
/// for its own household. A household belongs to one test, so tests that share the system never share a failure.
/// </summary>
public sealed class ScriptedBlobs(IBlobStore inner) : IBlobStore
{
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, byte>> _held = new();
    private readonly ConcurrentDictionary<Guid, int> _storesLeft = new();
    private readonly ConcurrentDictionary<Guid, int> _stored = new();
    private readonly ConcurrentDictionary<Guid, bool> _refusingRemovals = new();
    private readonly ConcurrentDictionary<Guid, int> _reads = new();
    private readonly ConcurrentDictionary<Guid, bool> _failingReads = new();
    private readonly ConcurrentDictionary<
        Guid,
        (int After, bool Uncancellable, ScriptedHold Hold)
    > _heldStores = new();
    private readonly ConcurrentDictionary<Guid, bool> _timingOutRemovals = new();

    /// <summary>How many blobs the household holds, as the calls through this store left them.</summary>
    public int CountHeldBlobs(Guid householdId) =>
        _held.TryGetValue(householdId, out var ids) ? ids.Count : 0;

    /// <summary>How many blobs the household has had stored, whether or not they are still held.</summary>
    public int CountStores(Guid householdId) => _stored.GetValueOrDefault(householdId);

    /// <summary>How many reads of a blob the household has made.</summary>
    public int CountReads(Guid householdId) => _reads.GetValueOrDefault(householdId);

    /// <summary>The household's store fails every store after this many more.</summary>
    public void FailStoresAfter(Guid householdId, int stores) => _storesLeft[householdId] = stores;

    /// <summary>The household's store fails every read from now on.</summary>
    public void FailReads(Guid householdId) => _failingReads[householdId] = true;

    /// <summary>
    /// Holds the one store of the household that comes after this many more. An uncancellable one is a store already on its way: it
    /// finishes when released, whatever its token says by then.
    /// </summary>
    public ScriptedHold HoldStoreAfter(Guid householdId, int stores, bool uncancellable = false)
    {
        var hold = new ScriptedHold();
        _heldStores[householdId] = (stores, uncancellable, hold);
        return hold;
    }

    /// <summary>Every removal of the household's ends as a storage client's own time limit does.</summary>
    public void TimeOutRemovals(Guid householdId) => _timingOutRemovals[householdId] = true;

    public void RefuseRemovals(Guid householdId) => _refusingRemovals[householdId] = true;

    public void AllowRemovals(Guid householdId) => _refusingRemovals[householdId] = false;

    public async Task<BlobId> StoreAsync(
        Guid householdId,
        Blob blob,
        CancellationToken cancellationToken = default
    )
    {
        if (_storesLeft.TryGetValue(householdId, out _))
        {
            var left = _storesLeft.AddOrUpdate(householdId, 0, (_, n) => n - 1);
            if (left < 0)
                throw new IOException("The blob store is down.");
        }

        cancellationToken = await WaitIfHeldAsync(householdId, cancellationToken);
        var id = await inner.StoreAsync(householdId, blob, cancellationToken);
        _held.GetOrAdd(householdId, _ => new())[id.Value] = 0;
        _stored.AddOrUpdate(householdId, 1, (_, n) => n + 1);
        return id;
    }

    public Task<Blob?> ReadAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    )
    {
        _reads.AddOrUpdate(householdId, 1, (_, n) => n + 1);
        if (_failingReads.GetValueOrDefault(householdId))
            throw new IOException("The blob store is down.");

        return inner.ReadAsync(householdId, id, cancellationToken);
    }

    public async Task RemoveAllAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    )
    {
        if (_refusingRemovals.GetValueOrDefault(householdId))
            throw new IOException("The blob store is down.");

        await inner.RemoveAllAsync(householdId, cancellationToken);
        _held.TryRemove(householdId, out _);
    }

    public async Task<bool> RemoveAsync(
        Guid householdId,
        BlobId id,
        CancellationToken cancellationToken = default
    )
    {
        if (_refusingRemovals.GetValueOrDefault(householdId))
            throw new IOException("The blob store is down.");

        if (_timingOutRemovals.GetValueOrDefault(householdId))
            throw new TaskCanceledException("The blob store did not answer in time.");

        var removed = await inner.RemoveAsync(householdId, id, cancellationToken);
        if (_held.TryGetValue(householdId, out var ids))
            ids.TryRemove(id.Value, out _);
        return removed;
    }

    /// <summary>Waits out a hold on this store and answers the token the store goes on under.</summary>
    private async Task<CancellationToken> WaitIfHeldAsync(
        Guid householdId,
        CancellationToken cancellationToken
    )
    {
        if (!_heldStores.TryGetValue(householdId, out var held))
            return cancellationToken;
        if (held.After > 0)
        {
            _heldStores[householdId] = (held.After - 1, held.Uncancellable, held.Hold);
            return cancellationToken;
        }

        _heldStores.TryRemove(householdId, out _);
        var token = held.Uncancellable ? CancellationToken.None : cancellationToken;
        await held.Hold.WaitForReleaseAsync(token);
        return token;
    }
}
