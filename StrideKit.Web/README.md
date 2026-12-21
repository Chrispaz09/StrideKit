# StrideKit Web

The React app reads the active rotation from GET /api/shoes?archived=false. Retired shoes are excluded from the view. Starting mileage and suggested replacement mileage are recorded values. Keep current mileage, progress bars, run counts and performance sorting deferred until the API supplies those data.

## Local development

Use a Node version supported by the locked Vite release. From the solution root, start the configured development API with its existing database.

```powershell
dotnet run --project StrideKit.Api --launch-profile https
```

In a second PowerShell terminal run the following commands.

```powershell
Set-Location StrideKit.Web
npm ci
npm run dev
```

Open the local URL printed by Vite. Visual Studio uses the same dev command but skips automatic npm installation and production builds.

The Vite development proxy forwards /api to https://localhost:7032. Use a trusted ASP.NET development certificate and enable Node system CA support if needed. To use the API's local http profile instead, set `$env:STRIDEKIT_API_URL='http://localhost:5069'` before starting Vite. Production hosting must route /api to the backend on the same origin.

## Checks

Run `npm run lint` and `npm run build`. Check loading, empty rotation, retry, keyboard selection and narrow layouts. Selecting a shoe uses the loaded collection without another API call.

The local Inter font is distributed under the [SIL Open Font License](public/Inter-LICENSE.txt).
