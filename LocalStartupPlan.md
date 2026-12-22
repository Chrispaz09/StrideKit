# Local startup

Approved scope

1. Add a shared Visual Studio profile that starts the existing API http profile and StrideKit.Web together. Preserve personal profiles.
2. Align Vite with the loopback API on port 5069 and browser on port 5173. Keep the environment override and disable the Vite DevTools overlay. Leave production HTTPS and authorization unchanged.
3. Verify startup with a read-only request through Vite, check for overlay injection, and run the frontend checks.

## First-load recovery

Keep Add shoe visible and disabled until the rotation loads. Retry only the rotation GET after temporary network or server failures, with delays of 0.5, 1, 2 and 4 seconds. Cancel retries on unmount and keep Try again for persistent errors. Verify automatic recovery, manual retry and cancellation with simulated failures.
