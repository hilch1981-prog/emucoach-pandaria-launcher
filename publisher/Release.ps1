param(
 [Parameter(Mandatory=$true)][ValidateSet("gm","chat","control","ko","launcher")][string]$Component,
 [Parameter(Mandatory=$true)][ValidatePattern('^(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})\.(0|[1-9][0-9]{0,4})$')][string]$Version,
 [Parameter(Mandatory=$true)][string]$Repository,
 [Parameter(Mandatory=$true)][string]$SigningKey,
 [Parameter(Mandatory=$true)][string]$Output,
 [string]$Notes,
 [switch]$Publish
)
# Windows PowerShell 5.1. The DPAPI file is stored outside the repositories.
$ErrorActionPreference="Stop"
Add-Type -AssemblyName System.Security
Add-Type -AssemblyName System.IO.Compression
$repoNames=@{launcher="emucoach-pandaria-launcher";gm="emucoach-gm-addon";chat="emucoach-botchat-kr";control="emucoach-bot-control-kr";ko="emucoach-korean-patch"}
$folders=@{launcher="PandariaLauncher";gm="GMminibar-LoA";chat="BotChatKR";control="MoP_BotControl_KR";ko="Pandaria-koKR"}
$repo="hilch1981-prog/"+$repoNames[$Component]
$dir=$folders[$Component]
$tag="emucoach-8.1-v"+$Version
$title=@{launcher="판다리아 통합 런처";gm="GM MINI BAR";chat="Bot Chat KR";control="Bot Control KR";ko="Pandaria Korean Patch"}[$Component]+" "+$Version+" | EmuCoach 8.1 (18414)"
$name=$dir+"-EmuCoach-8.1-v"+$Version+".zip"
$src=(Resolve-Path -LiteralPath $Repository).Path.TrimEnd('\')
$out=[IO.Path]::GetFullPath((Join-Path $Output ($Component+'-'+$Version)))
if($out.StartsWith($src+'\',[StringComparison]::OrdinalIgnoreCase)){throw "Use an output directory outside the repository."}
[IO.Directory]::CreateDirectory($out)|Out-Null
$utf=[Text.UTF8Encoding]::new($false,$true)
$requiredLauncher=$null
$paths=[Collections.Generic.List[string]]::new()
if($Component -eq 'launcher'){
 $paths.Add('판다리아 통합 런처.exe')
 $paths.Add('사용 안내.html')
 $app=Join-Path $src '완성\판다리아 통합 런처.exe'
 if([Reflection.AssemblyName]::GetAssemblyName($app).Version.ToString(3) -ne $Version){throw 'Assembly version mismatch'}
} elseif($Component -eq 'ko'){
 $items='auction','auction_world','bot_guilds','bot_guilds2','bot_zones','botfix','ko_bot_names','ko_full','ko_more','ko_patch_81','ko_patch_81_reward_text','pets_ko','rest_ko','system_ko'
 foreach($s in $items){$paths.Add("sql/$s.sql")}
 foreach($s in 'dbc/AreaTable.dbc','dbc/CreatureFamily.dbc','conf/authserver.conf','conf/worldserver.conf'){$paths.Add($s)}
 $migrations=Join-Path $src 'sql\updates'
 if(Test-Path -LiteralPath $migrations){
    $seen=@{}
    $fixCode=Join-Path (Split-Path -Parent $PSScriptRoot) 'setup\WorldDataFix.cs'
    if(!('WorldDataFix' -as [type])){Add-Type -TypeDefinition ([IO.File]::ReadAllText($fixCode,$utf)) -Language CSharp}
    foreach($file in Get-ChildItem -LiteralPath $migrations -File | Sort-Object Name){
      if($file.Name -cnotmatch '^[0-9]{4}[-_][a-z0-9_]{1,40}\.sql$'){throw "Use sql/updates/0001_example.sql for an idempotent world migration."}
      $number=$file.Name.Substring(0,4)
      if($seen.ContainsKey($number)){throw "Duplicate SQL number: $number"}
      $seen[$number]=$true
      if([WorldDataFix]::IsFix($file.Name)){
        $sql=[IO.File]::ReadAllText($file.FullName,$utf)
        $fix=[WorldDataFix]::ForFile($file.Name,$sql)
        $floor=[WorldDataFix]::MinimumLauncher($file.Name,$sql)
        if($floor){
          Write-Output ("DB fix {0} requires launcher >= {1}" -f $number,$floor)
          if(!$requiredLauncher -or $requiredLauncher -lt $floor){$requiredLauncher=$floor}
        }
        Write-Output ("DB fix {0} / world / {1} / verification {2}" -f $number,($fix.Tables -join ','),[bool]$fix.Verification)
      }
      $paths.Add('sql/updates/'+$file.Name)
    }
 }
} else {
 $toc="$dir/$dir.toc"
 $paths.Add($toc)
 $text=[IO.File]::ReadAllText((Join-Path $src $toc),$utf)
 if($text -cnotmatch ('(?m)^## Version: '+[regex]::Escape($Version)+'\r?$') -or $text -cnotmatch '(?m)^## Interface: 50400\r?$' -or $text -cnotmatch '(?m)^## X-EmuCoach: 8\.1\r?$' -or $text -cnotmatch '(?m)^## X-Build: 18414\r?$'){throw "Check version and target in $toc"}
 foreach($item in ($text -split '\r?\n')){
    $line=$item.Trim().Replace('\','/')
    if(!$line -or $line.StartsWith('#')){continue}
    if($line -cnotmatch '^(?:[A-Za-z0-9_-]+/){0,3}[A-Za-z0-9_-]+\.lua$'){throw "Unsupported addon file $line"}
    $paths.Add($dir+'/'+$line)
 }
}
if(($paths|Sort-Object -Unique).Count -ne $paths.Count -or $paths.Count -lt 2 -or $paths.Count -gt 256){throw 'Invalid file list'}
$zipPath=Join-Path $out $name
$total=0
$stream=[IO.File]::Open($zipPath,[IO.FileMode]::Create,[IO.FileAccess]::Write,[IO.FileShare]::None)
try{
 $zip=[IO.Compression.ZipArchive]::new($stream,[IO.Compression.ZipArchiveMode]::Create,$true)
 try{
 foreach($path in $paths){
   $inputPath=if($Component -eq 'launcher' -and $path.EndsWith('.exe')){$app}else{Join-Path $src $path}
   $f=Get-Item -LiteralPath $inputPath
   if(!$f -or $f.PSIsContainer -or $f.Length -le 0 -or $f.Length -gt 48MB){throw "Invalid input $path"}
   $walk=$f
   while($walk -and $walk.FullName -ne $src){
     if($walk.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Links are not supported: $path"}
     if($walk.PSIsContainer){$walk=$walk.Parent}else{$walk=$walk.Directory}
   }
   $total+=$f.Length
   if($total -gt 96MB){throw 'Too many expanded bytes'}
   $data=[IO.File]::ReadAllBytes($f.FullName)
   if(!$path.EndsWith('.dbc') -and !$path.EndsWith('.exe')) {
     $text=$utf.GetString($data)
     if($text -match '(?i)github_pat_|gh[opsru]_[0-9a-z]{25,}|-----BEGIN [^-\n]*PRIVATE KEY-----|[a-z]:\\Users\\|[a-z]:\\CODEX\\'){throw "Private material in $path"}
     if($path.EndsWith('.conf') -and $text -match '(?m)^[ \t]*[\w.]+[ \t]*=(?![ \t]*""[ \t]*\r?$)'){throw "Config must have empty placeholder values: $path"}
     if($path.EndsWith('.sql') -and $text -match '(?im)^[ \t]*(?:source\b|system\b|\\[!.]|load\s+data\b|install\s+plugin\b|set\s+global\b|grant\b|create\s+user\b|alter\s+user\b)'){throw "Unsupported SQL in $path"}
   }
   $entry=$zip.CreateEntry($path,[IO.Compression.CompressionLevel]::Optimal)
   $entry.LastWriteTime=[DateTimeOffset]::new(2024,1,1,0,0,0,[TimeSpan]::Zero)
   $dst=$entry.Open()
   try{$dst.Write($data,0,$data.Length)}finally{$dst.Dispose()}
 }
 }finally{$zip.Dispose()}
}finally{$stream.Dispose()}
$bytes=(Get-Item -LiteralPath $zipPath).Length
if($bytes -gt 40MB){throw 'Archive too large'}
$hash=(Get-FileHash -LiteralPath $zipPath -Algorithm SHA256).Hash
$body=(('EMUCOACH/8.1','18414',$Component,$Version,$name,$bytes.ToString([Globalization.CultureInfo]::InvariantCulture),$hash)-join [char]10)+[char]10
$raw=[Text.Encoding]::ASCII.GetBytes($body)
$cs=[Security.Cryptography.CspParameters]::new(24)
$cs.Flags=[Security.Cryptography.CspProviderFlags]::CreateEphemeralKey
$key=[Security.Cryptography.RSACryptoServiceProvider]::new($cs)
$key.PersistKeyInCsp=$false
try{
 $clear=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $SigningKey).Path),$null,[Security.Cryptography.DataProtectionScope]::CurrentUser)
 $key.ImportCspBlob($clear)
 if($key.ToXmlString($false) -cne [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'public.xml')).Trim()){throw 'Wrong publishing key'}
 $sig=$key.SignData($raw,'SHA256')
 if(!$key.VerifyData($raw,'SHA256',$sig)){throw 'Signing failure'}
}finally{if($clear){[Array]::Clear($clear,0,$clear.Length)};$key.Dispose()}
$manifest=Join-Path $out 'EmuCoach-8.1.update'
$sums=Join-Path $out 'SHA256SUMS.txt'
[IO.File]::WriteAllText($manifest,($body+[Convert]::ToBase64String($sig)+[char]10),[Text.Encoding]::ASCII)
$sumLines=$hash+'  '+$name+[char]10
$publishFiles=@($zipPath,$manifest,$sums)
if($Component -eq 'launcher'){
 # Forum posts use one evergreen URL. The updater continues to consume the
 # immutable, versioned file named by the signed manifest.
 $aliasName='PandariaLauncher-EmuCoach-8.1.zip'
 $aliasPath=Join-Path $out $aliasName
 if(Test-Path -LiteralPath $aliasPath){
   $priorAlias=Get-Item -LiteralPath $aliasPath -Force
   if($priorAlias.PSIsContainer -or ($priorAlias.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Unsafe alias target'}
 }
 [IO.File]::Copy($zipPath,$aliasPath,$true)
 if((Get-FileHash -LiteralPath $aliasPath -Algorithm SHA256).Hash -cne $hash){throw 'Latest ZIP mismatch'}
 $publishFiles+=$aliasPath
 $sumLines+=$hash+'  '+$aliasName+[char]10
}
[IO.File]::WriteAllText($sums,$sumLines,[Text.Encoding]::ASCII)
Write-Output ("{0} {1}  {2} files  {3} bytes  {4}" -f $repo,$tag,$paths.Count,$bytes,$hash)
if(!$Publish){return}
if(!$Notes -or !(Test-Path -LiteralPath $Notes -PathType Leaf)){throw 'Release notes are required for -Publish'}
function Invoke-GitHubReleaseCli {

  $result= & gh @args
  if($LASTEXITCODE -ne 0){throw 'GitHub CLI request failed'}
  return $result
}
if($Component -eq 'ko' -and $requiredLauncher){
 $latestLauncher=Invoke-GitHubReleaseCli api 'repos/hilch1981-prog/emucoach-pandaria-launcher/releases/latest' --jq '.tag_name'
 if($latestLauncher -cnotmatch '^emucoach-8\.1-v([0-9]+\.[0-9]+\.[0-9]+)$' -or [version]$Matches[1] -lt $requiredLauncher){
   throw "Publish launcher $requiredLauncher or later before this DB fix"
 }
}
$head=(Invoke-GitHubReleaseCli api "repos/$repo/commits/main" --jq '.sha').Trim()
if($head -notmatch '^[a-f0-9]{40}$'){throw 'Cannot determine upstream commit'}
if($Component -eq 'launcher'){
 $local= & git -C $src rev-parse HEAD
 if($LASTEXITCODE -ne 0 -or $local -ne $head){throw 'Push this launcher source commit to main first'}
 $dirty= & git -C $src status --porcelain
 if($LASTEXITCODE -ne 0 -or $dirty){throw 'Uncommitted launcher changes'}
} else {
$files=Invoke-GitHubReleaseCli api "repos/$repo/git/trees/$head`?recursive=1" --jq '.tree[]|select(.size!=null)|[.path,.sha]|@tsv'
$byPath=@{}
foreach($pair in $files){$q=$pair.Split([char]9);$byPath[$q[0]]=$q[1]}
foreach($rel in $paths){
 $ref= & git -C $src hash-object --no-filters -- $rel
 if($LASTEXITCODE -ne 0 -or !$ref -or $ref -cne $byPath[$rel]){throw "Commit and push the exact file first: $rel"}
}
}
$recent=Invoke-GitHubReleaseCli api "repos/$repo/releases?per_page=100" --jq '.[]|select(.draft==false and .prerelease==false)|.tag_name'
foreach($old in $recent){if($old -match '^emucoach-8\.1-v(\d+\.\d+\.\d+)$' -and [version]$Matches[1] -ge [version]$Version){throw 'Increase the version. Existing releases are never replaced.'}}
if($Component -eq 'ko' -and $recent){
 $last=Invoke-GitHubReleaseCli api "repos/$repo/releases/latest" --jq '.tag_name'
 if($last -cnotmatch '^emucoach-8\.1-v[0-9]+\.[0-9]+\.[0-9]+$'){throw "Unexpected previous release $last"}
 $oldTree=Invoke-GitHubReleaseCli api "repos/$repo/git/trees/$($last)?recursive=1" --jq '.tree[]|select(.size!=null)|[.path,.sha]|@tsv'
 $prior=@($oldTree|Where-Object {$_ -cmatch '^sql/updates/[^/]+\.sql\t'}|Sort-Object)
 $now=@($paths|Where-Object {$_ -clike 'sql/updates/*.sql'}|Sort-Object)
 for($i=0;$i -lt $prior.Count;$i++){
   $pair=$prior[$i].Split([char]9)
   if($i -ge $now.Count -or $pair[0] -cne $now[$i] -or $pair[1] -cne $byPath[$pair[0]]){
     throw "Keep all existing translation and DB fix files in order. Add a new number after the last one."
   }
 }
}
$existingDrafts=Invoke-GitHubReleaseCli api "repos/$repo/releases?per_page=100" --jq '.[]|select(.draft==true)|.tag_name'
if($tag -notin @($existingDrafts)){
$h=Invoke-GitHubReleaseCli release create $tag @publishFiles --repo $repo --title $title --notes-file $Notes --target $head --draft
}
$draft=Invoke-GitHubReleaseCli release view $tag --repo $repo --json "assets,isDraft,targetCommitish"|ConvertFrom-Json
if(!$draft.isDraft -or $draft.targetCommitish -ne $head -or $draft.assets.Count -ne $publishFiles.Count){throw 'Check the draft release'}
foreach($f in $publishFiles){
 $p=Get-Item -LiteralPath $f
 $a=@($draft.assets|Where-Object {$_.name -ceq $p.Name})
 if($a.Count -ne 1 -or $a[0].size -ne $p.Length -or $a[0].digest -ne ('sha256:'+(Get-FileHash -LiteralPath $f).Hash)){throw "Draft verification failed: $($p.Name)"}
}
Invoke-GitHubReleaseCli release edit $tag --repo $repo --draft=false --latest
Write-Output ("https://github.com/"+$repo+"/releases/tag/"+$tag)
