# Threeward's launch, a step at a time. LAUNCH.md has the whole checklist, including the steps only you
# can do. Run it from anywhere in Windows PowerShell, with the GitHub CLI (gh) signed in:
#
#   powershell -File packaging\launch.ps1                    what is done and what is next
#   powershell -File packaging\launch.ps1 release 1.3.0      set the version everywhere, commit, tag, push:
#                                                            GitHub builds the downloads and drafts the release
#   powershell -File packaging\launch.ps1 domain threeward.com
#                                                            point the website at a domain you bought, then HTTPS only
#   powershell -File packaging\launch.ps1 winget             send the newest release to winget (shows it, then asks)
#   powershell -File packaging\launch.ps1 store <Name> <Publisher> <PublisherDisplayName>
#                                                            the Store package, with Partner Center's Product identity
param([string]$Step = "status", [string]$Value, [string]$Publisher, [string]$PublisherName)

$repo = (Resolve-Path "$PSScriptRoot\..").Path
$github = "AsserAl1012/Threeward"
$site = "185.199.108.153", "185.199.109.153", "185.199.110.153", "185.199.111.153"   # GitHub Pages
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

function Write-Line($done, [string]$what, [string]$next) {
    if ($null -eq $done) { Write-Host "  [?] $what - could not check just now" -ForegroundColor Yellow; return }
    if ($done) { Write-Host "  [x] $what" -ForegroundColor Green; return }
    Write-Host "  [ ] $what" -ForegroundColor Yellow
    if ($next) { Write-Host "        next: $next" }
}

# gh writes "not found" to stderr. Windows PowerShell would turn that into an error; this keeps it quiet.
function Invoke-GitHub { $ErrorActionPreference = "Continue"; gh.exe @args 2>$null }

# Asks the domain's own registry (RDAP, through rdap.org, which knows the registry for every ending). A domain
# nobody holds comes back "not found". $null when no registry answered: "not sure" must never read as "free".
function Test-Registered([string]$domain) {
    try { $null = Invoke-RestMethod "https://rdap.org/domain/$domain" -Headers @{ Accept = "application/rdap+json" }; return $true }
    catch [Net.WebException] { if ($_.Exception.Response -and [int]$_.Exception.Response.StatusCode -eq 404) { return $false } }
    catch { }
    return $null
}

function Get-Version { ([xml](Get-Content "$repo\src\Directory.Build.props")).Project.PropertyGroup.Version }

function Show-Status {
    Write-Host "Threeward's launch - LAUNCH.md has every step, including the ones only you can do."
    foreach ($domain in "threeward.com", "threeward.co.uk") {
        Write-Line (Test-Registered $domain) "$domain is registered - check it is yours" "buy it (LAUNCH.md, step 1)"
    }
    $pages = Invoke-GitHub api "repos/$github/pages" | ConvertFrom-Json
    if ($LASTEXITCODE) { $pages = $null }   # "Not Found" comes back as JSON too
    Write-Line ($null -ne $pages) "The website is on" "merge the website, then: gh api --method POST repos/$github/pages -f build_type=legacy -f source[branch]=main -f source[path]=/"
    if ($pages) {
        Write-Host "        $($pages.html_url)"
        Write-Line ([bool]$pages.cname) "It has its own domain" "launch.ps1 domain threeward.com"
        Write-Line ([bool]$pages.https_enforced) "It is HTTPS only" "launch.ps1 domain threeward.com"
    }
    $version = Get-Version
    $released = Invoke-GitHub release view "v$version" --repo $github --json isDraft | ConvertFrom-Json
    Write-Line ($released -and -not $released.isDraft) "Version $version is released" "launch.ps1 release <next version>, or publish its draft on GitHub"
    $variables = Invoke-GitHub variable list --repo $github --json name | ConvertFrom-Json
    Write-Line (@($variables | Where-Object name -eq "SIGNPATH_PROJECT_SLUG").Count -gt 0) "Releases are code-signed (SignPath)" "apply at https://signpath.org/apply (LAUNCH.md)"
    $null = Invoke-GitHub api "repos/microsoft/winget-pkgs/contents/manifests/a/AsserAl1012/Threeward"
    Write-Line ($LASTEXITCODE -eq 0) "Threeward is in winget" "launch.ps1 winget"
    Write-Host "  [?] The Microsoft Store listing - only Partner Center knows: https://partner.microsoft.com/dashboard"
}

# Set the version in its two places and in the download names the docs show, commit, tag, push.
function Publish-Release([string]$version) {
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw "Give the new version, like: launch.ps1 release 1.3.0" }
    Push-Location $repo
    try {
        if (git status --porcelain) { throw "There are changes not committed yet. Commit them, or put them aside, first." }
        if ((git branch --show-current) -ne "main") { throw "Switch to main first." }
        git pull --ff-only origin main
        if ($LASTEXITCODE) { throw "Could not bring main up to date." }
        $old = Get-Version
        if ($version -eq $old) { throw "The version is already $version." }
        $edits = @{
            "src\Directory.Build.props" = @("<Version>$old</Version>", "<Version>$version</Version>")
            "installer\PassVault.iss"   = @("#define AppVersion    `"$old`"", "#define AppVersion    `"$version`"")
        }
        foreach ($doc in "README.md", "MANUAL.md", "DEVELOPING.md") { $edits[$doc] = @("-$old-", "-$version-") }
        $changed = @{}   # every file is checked before any is written
        foreach ($file in $edits.Keys) {
            $text = [IO.File]::ReadAllText((Join-Path $repo $file))
            $from, $to = $edits[$file]
            if (-not $text.Contains($from)) { throw "$file has no '$from' to change. Nothing was changed." }
            $changed[$file] = $text.Replace($from, $to)
        }
        foreach ($file in $changed.Keys) { [IO.File]::WriteAllText((Join-Path $repo $file), $changed[$file]) }   # UTF-8, no BOM, line endings kept
        git --no-pager diff --stat
        if ((Read-Host "Commit this as Threeward $version, tag it v$version and push? GitHub then builds the downloads and drafts the release (yes/no)") -ne "yes") {
            git checkout -- .
            Write-Host "Nothing changed."
            return
        }
        git commit -qam "Threeward $version"
        if ($LASTEXITCODE) { throw "The commit failed. Nothing was tagged or pushed." }
        git tag "v$version"
        if ($LASTEXITCODE) { throw "Tagging failed - is there a v$version already? The commit is here; nothing was pushed." }
        git push --atomic origin main "v$version"   # both or neither: a tag alone would start a release
        if ($LASTEXITCODE) {
            throw ("The push failed, so nothing reached GitHub. The commit and the tag v$version are still here. If main " +
                   "moved on GitHub: git pull --rebase origin main, git tag -f v$version, then git push --atomic origin main v$version")
        }
        Write-Host "Building: https://github.com/$github/actions"
        Write-Host "When it is green, the draft is at https://github.com/$github/releases - write the notes, check the files, publish."
    }
    finally { Pop-Location }
}

function Set-Domain([string]$domain) {
    if (-not $domain) { throw "Give the domain, like: launch.ps1 domain threeward.com" }
    $registered = Test-Registered $domain
    if ($null -eq $registered) { throw "Could not reach the registry for $domain. Try again in a minute." }
    if (-not $registered) { throw "$domain is not registered yet. Buy it first (LAUNCH.md, step 1)." }
    $a = @(Resolve-DnsName $domain -Type A -DnsOnly -ErrorAction SilentlyContinue | Where-Object Type -eq "A" | ForEach-Object IPAddress)
    if ($a.Count -eq 0 -or @($a | Where-Object { $site -notcontains $_ }).Count -gt 0) {
        Write-Host "$domain does not point at GitHub yet. At your registrar, add:"
        foreach ($ip in $site) { Write-Host "    $domain  A     $ip" }
        foreach ($n in 0..3) { Write-Host "    $domain  AAAA  2606:50c0:800$($n)::153" }
        Write-Host "    www.$domain  CNAME  asseral1012.github.io"
        Write-Host "At Cloudflare, set each of these to 'DNS only' (the grey cloud). Through Cloudflare's proxy the domain"
        Write-Host "does not point at GitHub, and GitHub cannot make its HTTPS certificate."
        Write-Host "Also verify the domain at https://github.com/settings/pages (Add a domain), so nobody else can use it"
        Write-Host "on GitHub Pages: it shows a TXT record to add. Then run this again - DNS can take a few hours."
        return
    }
    Invoke-GitHub api --method PUT "repos/$github/pages" -f "cname=$domain"
    if ($LASTEXITCODE) { throw "GitHub refused the domain. Is the website on? Run launch.ps1 to see." }
    Write-Host "The website is moving to https://$domain. Waiting for GitHub's HTTPS certificate - up to an hour."
    for ($minute = 0; $minute -lt 70; $minute++) {
        $state = Invoke-GitHub api "repos/$github/pages" --jq ".https_certificate.state"
        if ($state -eq "approved" -or $state -eq "issued") { break }
        Start-Sleep -Seconds 60
    }
    Invoke-GitHub api --method PUT "repos/$github/pages" -F https_enforced=true
    if ($LASTEXITCODE) { throw "HTTPS is not ready yet (certificate: $state). Run this again later." }
    Write-Host "Done: https://$domain is HTTPS only. security.txt now counts too: https://$domain/.well-known/security.txt"
    Write-Host "GitHub added a CNAME file to main - pull before your next commit."
}

# winget takes a new package as a pull request on microsoft/winget-pkgs. Komac writes the manifest from the
# installer itself (Inno Setup, per user), shows it, then asks Submit / Edit / Exit: only Submit opens the
# pull request, from your GitHub account. One run, so what you see is what is sent.
function Send-Winget {
    if (-not (Get-Command komac -ErrorAction SilentlyContinue)) { throw "Install Komac first:  winget install RussellBanks.Komac" }
    $tag = Invoke-GitHub release view --repo $github --json tagName --jq ".tagName"
    if (-not $tag) { throw "There is no published release yet." }
    $version = $tag.TrimStart("v")
    $url = "https://github.com/$github/releases/download/$tag/Threeward-$version-setup.exe"
    $null = Invoke-GitHub api "repos/microsoft/winget-pkgs/contents/manifests/a/AsserAl1012/Threeward"
    $send = if ($LASTEXITCODE -eq 0) { @("update", "AsserAl1012.Threeward", "--version", $version, "--urls", $url) }
            else { @("new", "AsserAl1012.Threeward", "--version", $version, "--urls", $url, "--publisher", "Threeward",
                     "--package-name", "Threeward", "--moniker", "threeward", "--license", "GPL-3.0",
                     "--license-url", "https://github.com/$github/blob/main/LICENSE", "--package-url", "https://github.com/$github",
                     "--publisher-url", "https://github.com/AsserAl1012", "--publisher-support-url", "https://github.com/$github/issues",
                     "--short-description", "A password manager that opens only with your USB stick, your PC's security chip and your PIN.") }
    $env:GITHUB_TOKEN = Invoke-GitHub auth token
    komac @send
    if ($LASTEXITCODE) { throw "Komac stopped with an error." }
    Write-Host "If you sent it, the first time only: on that pull request, comment  @microsoft-github-policy-service agree"
    Write-Host "to sign Microsoft's contributor licence agreement."
}

function Build-Store([string]$name, [string]$publisher, [string]$publisherName) {
    if (-not $publisherName) {
        throw "Give the three values Partner Center shows under Product identity, in quotes:`n  launch.ps1 store `"<Package/Identity/Name>`" `"<Package/Identity/Publisher>`" `"<Package/Properties/PublisherDisplayName>`""
    }
    & "$PSScriptRoot\windows\make-msix.ps1" -Name $name -Publisher $publisher -PublisherName $publisherName
    Write-Host "Upload that .msix in Partner Center, under Packages. LAUNCH.md says what else the first submission needs."
}

switch ($Step) {
    "status"  { Show-Status }
    "release" { Publish-Release $Value }
    "domain"  { Set-Domain $Value }
    "winget"  { Send-Winget }
    "store"   { Build-Store $Value $Publisher $PublisherName }
    default   { Get-Content $PSCommandPath -TotalCount 11 | Select-Object -Skip 2 }
}
