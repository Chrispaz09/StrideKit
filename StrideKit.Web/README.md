# StrideKit Web

The React app reads the active rotation from GET /api/shoes?archived=false. Retired shoes are excluded from the view. Starting mileage and suggested replacement mileage are recorded values. Keep current mileage, progress bars, run counts and performance sorting deferred until the API supplies those data.

## Local development

Use a Node version supported by the locked Vite release. Run `npm ci` in StrideKit.Web on first setup or after dependency changes.

In Visual Studio, select **StrideKit Local** from the startup dropdown and press F5. Reopen StrideKit.sln if the profile is missing. This starts the API with its `http` profile and the web project on http://localhost:5173. The API uses your configured development database. Changes made here persist.

For command-line development, start the API from the solution root.

```powershell
dotnet run --project StrideKit.Api --launch-profile http
```

In a second PowerShell terminal run the following commands.

```powershell
Set-Location StrideKit.Web
npm run dev
```

Open the local URL printed by Vite. Visual Studio uses the same dev command but skips automatic npm installation and production builds.

Vite forwards /api to http://localhost:5069 over loopback. Set `STRIDEKIT_API_URL` before starting Vite to override the target. Vite stops if port 5173 is occupied so Visual Studio cannot silently launch a different instance. Production hosting must route /api to the backend on the same origin.

## Checks

Run `npm run lint` and `npm run build`. Check loading, empty rotation, retry, keyboard selection and narrow layouts. Selecting a shoe uses the loaded collection without another API call.

The local Inter font is distributed under the [SIL Open Font License](public/Inter-LICENSE.txt).
