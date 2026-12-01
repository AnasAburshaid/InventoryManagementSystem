# Development test users

Run the provisioning command from the repository root. It uses the configured local SQL Server demo database and the existing active Admin account and warehouses.

| Login email | Amman Central DC | Zarqa Cold Storage | Irbid Tech Hub |
| --- | --- | --- | --- |
| Existing Admin email | Global Admin | Global Admin | Global Admin |
| manager.amman@inventory.example.test | Manager | — | — |
| supervisor.amman@inventory.example.test | Supervisor | — | — |
| employee.amman@inventory.example.test | Employee | — | — |
| employee.zarqa@inventory.example.test | — | Employee | — |
| regional.manager@inventory.example.test | — | Manager | Supervisor |
| unassigned.user@inventory.example.test | — | — | — |
| revoked.user@inventory.example.test | Supervisor (inactive) | Employee | — |

Use a dedicated development password of at least 16 characters with uppercase, lowercase, a digit, and a symbol. The seven new accounts use this password when created. The existing Admin uses its current credentials. Keep the regular API JWT configuration available through local configuration.

In PowerShell, the following runs the command in a child session so its environment settings are temporary. The password prompt masks input.

```powershell
powershell -NoProfile -Command {
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    $env:DOTNET_ENVIRONMENT = 'Development'
    $env:ConnectionStrings__DefaultConnection = 'Server=lpc:localhost;Database=InventoryWarehouseManagementDB;Integrated Security=True;TrustServerCertificate=True'
    $secret = Read-Host 'Development test user password' -AsSecureString
    try {
        $env:DevelopmentTestUsers__Password = [System.Net.NetworkCredential]::new('', $secret).Password
        dotnet run --project InventoryManagementSystem.API --no-launch-profile -- --seed-development-users
        exit $LASTEXITCODE
    } finally {
        Remove-Item Env:DevelopmentTestUsers__Password -ErrorAction SilentlyContinue
        $secret.Dispose()
    }
}
```

Add `--rollback` after `--seed-development-users` to exercise provisioning and roll back the entire transaction. A committed rerun skips matching accounts and preserves their passwords. The command stops if an account or its assignments conflict with this matrix. A conflict can reflect purposeful changes made during authorization testing, so check the affected user's assignments in the existing administration workflow before running again.

The command requires the demo sales history marker in the local database and rejects other databases or environments. Normal API startup does not run this command.
