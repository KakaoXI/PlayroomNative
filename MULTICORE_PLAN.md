# Kestrel multi-core plan (PPSA01325)

Measured 2026-11-28 on i7-13700K + RTX 5080 (see KNOWN_ISSUES.md for raw numbers):

- One Kestrel host thread — the GPU command processor (`GuestGpu::ThreadRun`) — runs at ~98 % of a core.
  It parses the PM4 command stream of **all** queues (graphics + 56 compute queues), prepares every draw and records
  every Vulkan command. The RTX 5080 stays at 44–56 % load, the guest CPU threads at 20–30 % each.
- Per-draw cost is flat: shader resource materialization ~26 %, buffer upload/copies ~20 %, NVIDIA driver
  (vkCmd*) ~16–24 %, image/buffer cache lookups, locks, allocations.
- ~8,000 resource materializations per frame; only ~1 % repeat the previous draw's inputs, so memoization is not
  the answer.

## Steps (each one measured before the next)

| # | Change | Expected effect | Status |
|---|---|---|---|
| 0 | Occlusion-query fallback (`KYTY_OCCLUSION_QUERIES=0`) | removes CPU↔GPU wait on release-mem | done, small |
| 1 | Keep the command-processor thread on a P-core: priority highest, no power throttling, performance CPU sets (patch 0003) | up to +30–40 % if it was landing on E-cores | built, to measure |
| 2 | Deferred Vulkan recording: the command processor fills a lock-free queue of recorded commands; a second thread replays them into `vk::CommandBuffer` (all recording already goes through `CommandBuffer::Handle()`) | moves driver + bind/record cost (~20–25 %) to another core | design |
| 3 | Compute queues on their own processor thread (shared caches need locking) | up to ~8 % (dispatches) | later |
| 4 | Cheaper per-draw materialization (no per-draw `std::vector` allocations, flat SRT reuse) | 5–15 % | later |

Goal: 30 fps minimum everywhere, 60 fps where possible. Steps 1–2 together are the realistic path to stable 60 in
CPU Plaza; GPU Jungle may need step 3–4 too.
