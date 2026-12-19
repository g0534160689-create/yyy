# SaferKiosk Windows compatibility preflight
# Read-only: this script does not create accounts or change Windows policies.

$ErrorActionPreference = "Stop"
$cv = Get-ItemProperty -Path "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion"
$edition = [string]$cv.EditionID
$product = [string]$cv.ProductName
$build = [int]$cv.CurrentBuildNumber
$caption = [string](Get-CimInstance Win32_OperatingSystem).Caption

$proEditions = @("Professional", "ProfessionalN", "ProfessionalWorkstation", "ProfessionalEducation")
$advancedEditions = @("Enterprise", "EnterpriseN", "Education", "IoTEnterprise", "IoTEnterpriseS", "EnterpriseS")
$isPro = $edition -in $proEditions
$isAdvanced = $edition -in $advancedEditions
$isHome = $edition -match "^(Core|CoreN|CoreSingleLanguage|CoreCountrySpecific)$"

$assignedAccess = $isPro -or $isAdvanced
$shellLauncher = $isAdvanced
$osFamily = if ($build -ge 22000) { "Windows 11" } else { "Windows 10 או גרסה מוקדמת יותר" }
$admin = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
$assignedModule = [bool](Get-Module -ListAvailable -Name AssignedAccess | Select-Object -First 1)

Write-Host ""
Write-Host "============================================" -ForegroundColor Cyan
Write-Host "       SaferKiosk - בדיקת תאימות Windows" -ForegroundColor Cyan
Write-Host "============================================" -ForegroundColor Cyan
Write-Host "מערכת:       $osFamily"
Write-Host "מהדורה:      $product ($edition)"
Write-Host "Build:       $build"
Write-Host "חשבון מנהל:  $admin"
Write-Host ""

if ($assignedAccess) {
    Write-Host "[נתמך] Assigned Access - חוויית קיוסק מוגבלת / מרובת יישומים." -ForegroundColor Green
    Write-Host "יש לבצע הגדרה ייעודית ובדיקות לפני הפעלה."
} elseif ($isHome) {
    Write-Host "[לא נתמך] Assigned Access אינו זמין במהדורת Home." -ForegroundColor Yellow
    Write-Host "האפליקציה תוכל לפעול, אך נעילת Windows המערכתית אינה זמינה במסלול זה."
} else {
    Write-Host "[לא ידוע] לא ניתן לאמת תמיכה לפי מזהה המהדורה: $edition" -ForegroundColor Yellow
}

if ($shellLauncher) {
    Write-Host "[נתמך] Shell Launcher - זמין במהדורה זו." -ForegroundColor Green
} else {
    Write-Host "[לא זמין] Shell Launcher דורש Enterprise / Education / IoT Enterprise." -ForegroundColor Yellow
}

Write-Host "מודול AssignedAccess מותקן: $assignedModule"
Write-Host ""
Write-Host "הערת בטיחות:"
Write-Host "הבדיקה הזו לקריאה בלבד. היא לא משנה מדיניות, לא יוצרת משתמשים"
Write-Host "ולא מפעילה נעילה. לפני קביעת קיוסק יש לוודא חשבון מנהל נפרד"
Write-Host "ודרך שחזור שנבדקה בפועל."
Write-Host ""
[void](Read-Host "לחץ Enter לסיום")
