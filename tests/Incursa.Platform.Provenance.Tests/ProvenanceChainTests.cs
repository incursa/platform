// Copyright (c) Incursa
//
// Licensed under the Apache License, Version 2.0. See the LICENSE file in the project root.

using Incursa.Platform.Audit;
using Incursa.Platform.Contracts;
using Incursa.Platform.Correlation;
using Incursa.Platform.Operations;
using System.Globalization;

namespace Incursa.Platform.Provenance.Tests;

public sealed class ProvenanceChainTests
{
    /// <summary>Evidence is ordered deterministically from predecessor references.</summary>
    /// <intent>Make input enumeration order irrelevant to the validated chain.</intent>
    /// <scenario>Three valid entries are supplied head-first.</scenario>
    /// <behavior>The chain returns root, middle, and head order.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void CreateOrdersValidEvidenceFromRootToHead()
    {
        var root = CreateEvidence("event-1", 0, "hash-1");
        var middle = CreateEvidence("event-2", 1, "hash-2", root);
        var head = CreateEvidence("event-3", 2, "hash-3", middle);

        var chain = ProvenanceChain.Create([head, root, middle]);

        chain.Evidence.Select(static entry => entry.EvidenceId.Value)
            .ShouldBe(["event-1", "event-2", "event-3"]);
        chain.Root.ShouldBe(root);
        chain.Head.ShouldBe(head);
    }

    /// <summary>Predecessor fingerprints are part of chain identity.</summary>
    /// <intent>Detect a reference that points at the right id but wrong material content.</intent>
    /// <scenario>A successor supplies a different fingerprint for its predecessor.</scenario>
    /// <behavior>Chain creation fails.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void CreateRejectsMismatchedPreviousFingerprint()
    {
        var root = CreateEvidence("event-1", 0, "hash-1");
        var next = CreateEvidence(
            "event-2",
            1,
            "hash-2",
            previous: new ProvenanceEvidenceReference(root.EvidenceId, new OperationFingerprint("sha256-v1", "wrong")));

        Should.Throw<ArgumentException>(() => ProvenanceChain.Create([root, next]))
            .Message.ShouldContain("fingerprint");
    }

    /// <summary>Evidence chains are linear rather than branching graphs.</summary>
    /// <intent>Keep one deterministic concurrency head per chain.</intent>
    /// <scenario>Two entries reference the same predecessor.</scenario>
    /// <behavior>Chain creation rejects the fork.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void CreateRejectsForks()
    {
        var root = CreateEvidence("event-1", 0, "hash-1");
        var left = CreateEvidence("event-2", 1, "hash-2", root);
        var right = CreateEvidence("event-3", 1, "hash-3", root);

        Should.Throw<ArgumentException>(() => ProvenanceChain.Create([root, left, right]))
            .Message.ShouldContain("successor");
    }

    /// <summary>Revisions provide an optimistic-concurrency seam.</summary>
    /// <intent>Detect stale or skipped writes without prescribing a storage provider.</intent>
    /// <scenario>A successor skips from revision zero to revision two.</scenario>
    /// <behavior>Chain creation rejects the skipped revision.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void CreateRejectsSkippedRevisions()
    {
        var root = CreateEvidence("event-1", 0, "hash-1");
        var next = CreateEvidence("event-2", 2, "hash-2", root);

        Should.Throw<ArgumentException>(() => ProvenanceChain.Create([root, next]))
            .Message.ShouldContain("revisions");
    }

    /// <summary>Appending uses an observed head revision as a compare-and-swap seam.</summary>
    /// <intent>Let storage adapters reject stale writers without defining a provider API.</intent>
    /// <scenario>One append supplies a stale revision and another supplies the current revision.</scenario>
    /// <behavior>The stale append returns false while the current append returns the new chain.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void TryAppendChecksExpectedHeadRevision()
    {
        var root = CreateEvidence("event-1", 0, "hash-1");
        var next = CreateEvidence("event-2", 1, "hash-2", root);
        var chain = ProvenanceChain.Create([root]);

        chain.TryAppend(next, new ProvenanceRevision(1), out var stale).ShouldBeFalse();
        stale.ShouldBeNull();
        chain.TryAppend(next, new ProvenanceRevision(0), out var appended).ShouldBeTrue();
        appended!.Head.ShouldBe(next);
        chain.Head.ShouldBe(root);
    }

    /// <summary>A chain starts at revision zero.</summary>
    /// <intent>Keep revision semantics deterministic across storage providers.</intent>
    /// <scenario>A single root entry starts at revision one.</scenario>
    /// <behavior>Chain creation rejects the nonzero root.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void CreateRejectsNonzeroRootRevision()
    {
        var root = CreateEvidence("event-1", 1, "hash-1");

        Should.Throw<ArgumentException>(() => ProvenanceChain.Create([root]))
            .Message.ShouldContain("revision must be zero");
    }

    /// <summary>One chain cannot silently cross authority boundaries.</summary>
    /// <intent>Prevent unrelated tenant or aggregate evidence from being joined.</intent>
    /// <scenario>A successor uses a different operation authority scope.</scenario>
    /// <behavior>Chain creation rejects the scope change.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void CreateRejectsAuthorityScopeChanges()
    {
        var root = CreateEvidence("event-1", 0, "hash-1");
        var next = CreateEvidence("event-2", 1, "hash-2", root, authorityScope: "tenant-2");

        Should.Throw<ArgumentException>(() => ProvenanceChain.Create([root, next]))
            .Message.ShouldContain("authority scope");
    }

    /// <summary>One chain preserves its logical correlation flow.</summary>
    /// <intent>Keep chain traversal aligned with the Correlation authority.</intent>
    /// <scenario>A successor uses a different correlation id.</scenario>
    /// <behavior>Chain creation rejects the correlation change.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void CreateRejectsCorrelationChanges()
    {
        var root = CreateEvidence("event-1", 0, "hash-1");
        var next = CreateEvidence("event-2", 1, "hash-2", root, correlationId: "corr-2");

        Should.Throw<ArgumentException>(() => ProvenanceChain.Create([root, next]))
            .Message.ShouldContain("correlation id");
    }

    /// <summary>Evidence chronology cannot move backwards.</summary>
    /// <intent>Keep ordered evidence temporally coherent.</intent>
    /// <scenario>A successor occurred before its predecessor.</scenario>
    /// <behavior>Chain creation rejects the timestamp regression.</behavior>
    [Fact]
    [Trait("Category", "Unit")]
    public void CreateRejectsBackwardTimestamps()
    {
        var root = CreateEvidence(
            "event-1",
            0,
            "hash-1",
            occurredAtUtc: DateTimeOffset.Parse("2026-12-03T12:00:00Z", CultureInfo.InvariantCulture));
        var next = CreateEvidence(
            "event-2",
            1,
            "hash-2",
            root,
            occurredAtUtc: DateTimeOffset.Parse("2026-12-03T11:59:59Z", CultureInfo.InvariantCulture));

        Should.Throw<ArgumentException>(() => ProvenanceChain.Create([root, next]))
            .Message.ShouldContain("timestamps");
    }

    private static ProvenanceEvidence CreateEvidence(
        string evidenceId,
        long revision,
        string hash,
        ProvenanceEvidence? predecessor = null,
        string authorityScope = "tenant-1",
        string correlationId = "corr-1",
        DateTimeOffset? occurredAtUtc = null,
        ProvenanceEvidenceReference? previous = null)
    {
        return new ProvenanceEvidence(
            new AuditEventId(evidenceId),
            new ContractDescriptor(new ContractId("incursa.platform.provenance-evidence"), new ContractVersion(1, 0, 0)),
            occurredAtUtc ?? DateTimeOffset.Parse("2026-12-03T12:00:00Z", CultureInfo.InvariantCulture).AddMinutes(revision),
            new AuditActor("System", "test", null),
            new CorrelationContext(
                new CorrelationId(correlationId),
                null,
                null,
                null,
                DateTimeOffset.Parse("2026-12-03T12:00:00Z", CultureInfo.InvariantCulture)),
            new DurableOperationKey(authorityScope, "operation-1"),
            new OperationFingerprint("sha256-v1", hash),
            new ProvenanceRevision(revision),
            previous ?? (predecessor is null
                ? null
                : new ProvenanceEvidenceReference(predecessor.EvidenceId, predecessor.ContentFingerprint)));
    }
}
