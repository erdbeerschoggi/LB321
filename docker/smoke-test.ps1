# Gesamttest über das Gateway (PowerShell). Start im Ordner docker:   .\smoke-test.ps1
# Voraussetzung: docker compose up --build läuft. Passwörter wie in AuthService-data/users.json.
param(
    [string]$Gateway = "http://localhost:8000",
    [string]$StaffPassword = "CHANGE-ME-1",
    [string]$CustomerPassword = "CHANGE-ME-2",
    [string]$EventLog = "http://localhost:8015"
)
$ErrorActionPreference = "Stop"

function Login($user, $pw) {
    $body = @{ username = $user; password = $pw } | ConvertTo-Json
    (Invoke-RestMethod -Method Post -Uri "$Gateway/api/AuthService/login" -ContentType "application/json" -Body $body).token
}
function Call($method, $url, $token, $body = $null) {
    $h = @{ Authorization = "Bearer $token" }
    if ($null -ne $body) {
        Invoke-RestMethod -Method $method -Uri $url -Headers $h -ContentType "application/json" -Body ($body | ConvertTo-Json -Depth 5)
    } else {
        Invoke-RestMethod -Method $method -Uri $url -Headers $h
    }
}
function Step($text) { Write-Host "`n== $text" -ForegroundColor Cyan }

Step "1. Ohne Token: Erwartung 401"
try { Invoke-RestMethod "$Gateway/api/ArticleService/articles" | Out-Null; Write-Host "FEHLER: kein 401" -ForegroundColor Red }
catch { Write-Host "OK: $($_.Exception.Response.StatusCode.value__)" -ForegroundColor Green }

Step "2. Login Mitarbeiter und Kunde"
$staff = Login "mitarbeiter" $StaffPassword
$cust  = Login "kunde" $CustomerPassword
Write-Host "OK: Tokens erhalten" -ForegroundColor Green

Step "3. Kategorie und Artikel anlegen, Wareneingang 10"
$cat = Call Post "$Gateway/api/ArticleService/categories" $staff @{ name = "Pralinen-$(Get-Random)"; description = "Test" }
$art = Call Post "$Gateway/api/ArticleService/articles" $staff @{ name = "Praline Test"; categoryId = $cat.id; price = 2.5 }
$art = Call Post "$Gateway/api/ArticleService/articles/$($art.id)/goods-receipt" $staff @{ quantity = 10 }
Write-Host "OK: Artikel $($art.id), Bestand $($art.quantityInStock)" -ForegroundColor Green

Step "4. Kunde legt Profil an"
try {
    Call Post "$Gateway/api/ClientService/clients" $cust @{ firstName = "Kim"; lastName = "Muster"; email = "kim@example.ch" } | Out-Null
    Write-Host "OK: Profil angelegt" -ForegroundColor Green
} catch { Write-Host "Profil existiert schon (409): OK" -ForegroundColor Yellow }

Step "5. Kunde bestellt 3 Stück, Mitarbeiter kommissioniert -> ReadyToShip -> Shipped"
$order = Call Post "$Gateway/api/OrderService/orders" $cust @{ items = @(@{ articleId = $art.id; quantity = 3 }) }
Write-Host "Bestellung $($order.id): $($order.status)"
$o = Call Post "$Gateway/api/OrderService/orders/$($order.id)/pick" $staff;  Write-Host "-> $($o.status)"
$o = Call Post "$Gateway/api/OrderService/orders/$($order.id)/ready" $staff; Write-Host "-> $($o.status)"
$o = Call Post "$Gateway/api/OrderService/orders/$($order.id)/ship" $staff;  Write-Host "-> $($o.status)"

Step "6. Bestand muss von 10 auf 7 gesunken sein (Event PickOrder -> ArticleService)"
Start-Sleep -Seconds 3
$art2 = Call Get "$Gateway/api/ArticleService/articles/$($art.id)" $staff
if ($art2.quantityInStock -eq ($art.quantityInStock - 3)) { Write-Host "OK: Bestand $($art2.quantityInStock)" -ForegroundColor Green }
else { Write-Host "FEHLER: Bestand ist $($art2.quantityInStock), erwartet $($art.quantityInStock - 3)" -ForegroundColor Red }

Step "7. EventLog (nur intern, Port 8015) zählt die Events"
$count = Call Get "$EventLog/events/count" $staff
Write-Host "Events im EventLog: $($count.count)" -ForegroundColor Green
Call Get "$EventLog/events?type=OrderService&limit=5" $staff | Format-Table id, receivedAt, routingKey
