# 🌿 FluentCleaner Branching Strategy

![Project](https://img.shields.io/badge/Sentinel--Labs-Enterprise-0A66C2?style=flat-square)
![Tier](https://img.shields.io/badge/Fork-Tier%20C-blue?style=flat-square)
![Standard](https://img.shields.io/badge/Branch%20Standard-5--Role-brightgreen?style=flat-square)

> [!IMPORTANT]
> This file is the **only** place that defines how FluentCleaner branches relate to each other. It follows the central standard in `Docs/Upstream-Sync-Manual.md` (section 0). If any other document or agent suggests merging `main` into `custom`, or merging upstream straight into `main`, this file wins.

## 🧭 Branches

| Branch | Based on | Holds | Moves when upstream updates |
|---|---|---|---|
| `upstream-mirror` | `builtbybel/FluentCleaner` `main` | Pristine upstream, zero local commits | Reset to upstream by the sync engine (never by hand) |
| `custom` | `upstream-mirror` | Every long-lived SentinelLabs customization, including the Startup manager (`feat/startup-manager` is merged into `custom`) | **Rebased onto the new `upstream-mirror`** |
| `feat/<topic>`, `fix/<topic>` | `upstream-mirror` | One topic each, short-lived | **Rebased onto the new `upstream-mirror`** while it lives |
| `main` | n/a (integration) | `custom` plus any approved `feat/*` / `fix/*`; the deployable branch | Receives merges, never gives them |

```mermaid
flowchart TD
    upstream["builtbybel/FluentCleaner"] -->|reset-only| mirror["upstream-mirror"]
    mirror -->|base moves on every update| custom["custom"]
    mirror -->|base moves on every update| feat["feat/* , fix/*"]
    feat -->|merge| custom
    custom -->|merge| main["main (integration, deployed)"]
    feat -->|merge when approved| main
```

## 🔒 Rules

> [!WARNING]
> - **Never merge `main` into `custom` or into any `feat/*` / `fix/*`.** Merge direction is always topic, then `custom`, then `main`.
> - **Never merge `upstream-mirror` into `custom`, `feat/*` or `main`.** Rebase them onto it instead, so their base moves and `custom` stays "mirror plus our changes only".
> - **Never commit to `upstream-mirror` or `main` directly.** `main` only receives merge commits.
> - Resolve conflicts by hand, keeping the stronger of upstream and local behavior (see `UPSTREAM_DIVERGENCE_MAP.md`). Never use `-X ours` / `-X theirs`.

## 🔄 When `upstream-mirror` updates

1. Triage the new upstream commits in `UPSTREAM_SYNC_LEDGER.md` (one row per commit, skill `upstream-sync`).
2. Rebase `custom` onto the new `upstream-mirror`. Resolve each conflict once, keeping local features and taking the upstream change.
3. Rebase every living `feat/*` / `fix/*` onto the new `upstream-mirror` (or onto `custom` when the topic depends on it, and say so in the branch description).
4. Build and run `dotnet test FluentCleaner.Tests/FluentCleaner.Tests.csproj -c Release -p:Platform=x64`.
5. Merge `custom` (and approved topics) into `main`, then publish and deploy from `main`.
6. Push rebased branches with `--force-with-lease` only after explicit approval; never force-push `main`.

## 🧱 Why `feat/startup-manager` lives inside `custom`

The Startup page uses the Enterprise UI resources that exist only in `custom` (`DarkSlateCardStyle`, `Enterprise*Brush`, `HexToBrushConverter`, `MonoFont`, `ColumnHeaderStyle`, `SubtleCardStyle`, `ElectricAccentButtonStyle`, `DarkSecondaryButtonStyle`). On a bare `upstream-mirror` it builds but fails at runtime, so it ships as part of `custom`.
