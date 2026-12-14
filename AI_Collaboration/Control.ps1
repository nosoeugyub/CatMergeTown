# Run with PowerShell from a Git checkout. Remote writes are explicit actions only.
[CmdletBinding()]
param(
 [Parameter(Position=0)][ValidateSet('Status','Init','Claim','Release','Pause','Resume')][string]$Action='Status',
 [ValidateSet('OFFICE','HOME')][string]$Site,
 [ValidateSet('OFFICE','HOME','ANY')][string]$Next='ANY',
 [string]$Task,
 [string]$Note
)
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$false
function Invoke-RepoGit {
 $output = & git @args
 if ($LASTEXITCODE -ne 0) {throw "Git failed ($($args[0])). No work is authorized until Status is checked."}
 $output
}
Push-Location -LiteralPath (Join-Path $PSScriptRoot '..')
try {
 $root=Invoke-RepoGit rev-parse --show-toplevel
 if ((Resolve-Path $root).Path -ne (Get-Location).Path) {throw 'Script must be under the project root.'}
 $ref='refs/heads/ai-handoff-state'
 $line=Invoke-RepoGit ls-remote --heads origin $ref
 $old=''
 if($line){
  $old=($line -split '\s+')[0]
  Invoke-RepoGit fetch --quiet --no-tags origin $ref
  if((Invoke-RepoGit rev-parse FETCH_HEAD) -ne $old){throw 'Concurrent update. Check Status again.'}
  $state=(Invoke-RepoGit show "${old}:handoff.json" | Out-String) | ConvertFrom-Json
  if($state.version -ne 1 -or $state.mode -notin @('ACTIVE','READY','PAUSED')){throw 'Unexpected state.'}
 }
 if($Action -eq 'Status'){
  if(!$old){'UNINITIALIZED'}else{$state | Format-List}
  return
 }
 if(!$Site){throw 'Specify -Site OFFICE or HOME.'}
 if(!$old -and $Action -ne 'Init'){throw 'Initialize once with Init.'}
 if($old -and $Action -eq 'Init'){throw 'Already initialized.'}
 $head=Invoke-RepoGit rev-parse HEAD
 $branch=Invoke-RepoGit branch --show-current
 $utc=[DateTime]::UtcNow.ToString('o')
 if($Action -in 'Init','Claim','Release'){
  if(!$branch -or $branch -eq 'ai-handoff-state'){throw 'Use a named project branch.'}
  if(Invoke-RepoGit status --porcelain){throw 'Uncommitted files. Review them first. Nothing was staged.'}
  $remote=Invoke-RepoGit ls-remote --heads origin "refs/heads/$branch"
  if(!$remote -or ($remote -split '\s+')[0] -ne $head){throw 'Project HEAD must match the published branch.'}
 }
 switch($Action){
  'Init' {
   $state=[pscustomobject]@{version=1;mode='READY';owner='';next=$Site;task='';branch=$branch;commit=$head;note='Initial handoff';utc=$utc}
  }
  'Claim' {
   if($state.mode -ne 'READY' -or $state.next -notin @('ANY',$Site)){throw 'Unavailable or assigned elsewhere.'}
   if($state.branch -ne $branch -or $state.commit -ne $head){throw 'Branch or commit differs from handoff. Review and sync first.'}
   if($Task -notmatch '^[a-zA-Z0-9_-]{1,64}$'){throw 'Supply an ASCII task ID.'}
   $state.mode='ACTIVE';$state.owner=$Site;$state.task=$Task;$state.next=''
  }
  'Release' {
   if($state.mode -ne 'ACTIVE' -or $state.owner -ne $Site){throw 'Only active site may release.'}
   if([string]::IsNullOrWhiteSpace($Note)){throw 'Give a short non-sensitive handoff note.'}
   if($branch -ne $state.branch){throw 'Return to the claimed branch before release.'}
   Invoke-RepoGit merge-base --is-ancestor $state.commit $head
   $state.mode='READY';$state.owner='';$state.next=$Next;$state.branch=$branch;$state.commit=$head;$state.note=$Note
  }
  'Pause' {
   if($state.mode -ne 'ACTIVE' -or $state.owner -ne $Site){throw 'Only active site may pause.'}
   $state.mode='PAUSED'
  }
  'Resume' {
   if($state.mode -ne 'PAUSED' -or $state.owner -ne $Site){throw 'Only paused site may resume.'}
   $state.mode='ACTIVE'
  }
 }
 $state.utc=$utc
 $tmp=[IO.Path]::GetTempFileName()
 try {
  [IO.File]::WriteAllText($tmp,($state | ConvertTo-Json -Compress),[Text.UTF8Encoding]::new($false))
  $blob=Invoke-RepoGit hash-object -w -- $tmp
  $proc=[Diagnostics.Process]::new()
  $proc.StartInfo.FileName=(Get-Command git -CommandType Application | Select-Object -First 1).Source
  $proc.StartInfo.Arguments='mktree'
  $proc.StartInfo.WorkingDirectory=$root
  $proc.StartInfo.UseShellExecute=$false
  $proc.StartInfo.RedirectStandardInput=$true
  $proc.StartInfo.RedirectStandardOutput=$true
  $proc.StartInfo.CreateNoWindow=$true
  try {
   [void]$proc.Start()
   $proc.StandardInput.Write("100644 blob $blob$([char]9)handoff.json$([char]10)")
   $proc.StandardInput.Close()
   $tree=$proc.StandardOutput.ReadToEnd().Trim()
   $proc.WaitForExit()
   if($proc.ExitCode -ne 0){throw 'Tree creation failed.'}
  }finally{$proc.Dispose()}
  $params=@('commit-tree',$tree,'-m',"AI handoff $Action $Site")
  if($old){$params+=@('-p',$old)}
  $new=Invoke-RepoGit @params
  # A normal fast-forward push rejects concurrent sibling commits.
  Invoke-RepoGit push --quiet origin "${new}:$ref"
  $state | Format-List
 }finally{Remove-Item -LiteralPath $tmp}
}finally{Pop-Location}
