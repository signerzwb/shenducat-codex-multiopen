param(
 [Parameter(Mandatory=$true)][string]$ProfileDir,
 [switch]$InPackage,
 [switch]$Probe,
 [switch]$English
)
$ErrorActionPreference='Stop'
function Msg([string]$zh,[string]$en){if($English){return $en};return $zh}
function Read-RouteCredential([string]$Id,[string]$Authority,[string]$Root) {
 if($Id -notmatch '^[a-f0-9]{32}$'){throw (Msg '路由 ID 无效。' 'Invalid route ID.')}
 if(!(Test-Path -LiteralPath $Root -PathType Container)){return $null}
 if((Get-Item -LiteralPath $Root -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw (Msg '凭据目录不能是重定向路径。' 'The credential folder cannot be redirected.')}
 $f=Join-Path $Root ($Id.ToLowerInvariant()+'.bin')
 if(!(Test-Path -LiteralPath $f -PathType Leaf)){return $null}
 $item=Get-Item -LiteralPath $f -Force
 if(($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $item.Length -gt 16000){throw (Msg '凭据文件格式不正确，请重新保存密钥。' 'The saved credential is invalid. Save the API key again.')}
 Add-Type -AssemblyName System.Security
 $entropy=[Text.Encoding]::UTF8.GetBytes($Id.ToLowerInvariant()+[char]10+$Authority.ToLowerInvariant())
 try{
   $clear=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($f),$entropy,[Security.Cryptography.DataProtectionScope]::CurrentUser)
   try{
     $ret=[Text.Encoding]::UTF8.GetString($clear)
     if($ret -notmatch '^[!-~]{1,4096}$'){throw (Msg '无效的密钥。' 'Invalid API key.')}
     return $ret
   }finally{[Array]::Clear($clear,0,$clear.Length)}
 }catch{throw (Msg '无法解密这条路由的密钥，请在路由设置里重新保存。' 'Could not decrypt this route key. Save it again under Routes.')}
}
try{
 $profile=[IO.Path]::GetFullPath($ProfileDir)
 $parent=Split-Path -Parent $profile
 if($profile -notmatch '^[a-zA-Z]:\\' -or (Split-Path -Leaf $profile) -notmatch '^[a-f0-9]{32}$' -or (Split-Path -Leaf $parent) -ne 'ShenduCatCodexProfiles'){
  throw (Msg '指定的不是神都猫独立配置。' 'The path is not a ShenduCat isolated profile.')
 }
 if([IO.DriveInfo]::new([IO.Path]::GetPathRoot($profile)).DriveType -ne [IO.DriveType]::Fixed){throw (Msg '数据目录必须位于本机固定磁盘。' 'The data folder must be on a local fixed drive.')}
 $cur=Get-Item -LiteralPath $profile
 while($null -ne $cur){
  if(($cur.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0 -or $cur.Name -eq '.codex' -or $cur.Name -like 'OpenAI.Codex_*' -or $cur.Name -like '*OneDrive*'){throw (Msg '不允许从主配置、同步目录或重定向路径启动。' 'Cannot launch a routed instance from the primary profile, a synced folder, or a redirected path.')}
  $cur=$cur.Parent
 }
 $marker=Join-Path $parent '.shenducat-codex-v1'
 if((Get-Item -LiteralPath $marker -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw (Msg '数据目录标识不能是链接。' 'The data marker cannot be a link.')}
 if([IO.File]::ReadAllText($marker) -ne 'shenducat-codex-profile-root-v1'){throw (Msg '数据目录标识不匹配。' 'Data folder marker mismatch.')}
 $p=Get-AppxPackage -Name OpenAI.Codex
 if(!$p -or $p.Version.ToString() -notin '26.1123.13983.0','26.1201.5006.0'){
   throw (Msg '这个 Windows Codex 版本没有通过双开验证，已停止路由启动。' 'This Windows Codex build has not been verified for parallel launch. Routed launch was stopped.')
 }
 $exe=Join-Path $p.InstallLocation 'app\ChatGPT.exe'
 $ui=Join-Path $profile 'desktop-data'
 $home2=Join-Path $profile 'codex-home'
 $cfg=Join-Path $home2 'config.toml'
 foreach($file in $ui,$home2,$cfg){if((Get-Item -LiteralPath $file -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw (Msg '路由目录或配置不能是链接。' 'The route folder or config cannot be a link.')}}
 $route=[IO.File]::ReadAllText($cfg)
 $m=[regex]::Matches($route,'(?m)^base_url = "(https://[A-Za-z0-9.-]+(?::[0-9]+)?(?:/[A-Za-z0-9._~/-]*)?)"\r?$')
 if($m.Count -ne 1 -or $route -notmatch '(?m)^model_provider = "shenducat_route"\r?$' -or $route -notmatch '(?m)^env_key = "SHENDUCAT_ROUTE_KEY"\r?$'){throw (Msg '路由配置校验失败。' 'Route configuration validation failed.')}
 $destination=([uri]$m[0].Groups[1].Value).Authority
 if(!$InPackage){
   $arg='-NoProfile -STA -WindowStyle Hidden -ExecutionPolicy RemoteSigned -File "'+$PSCommandPath+'" -ProfileDir "'+$profile+'" -InPackage'
   if($Probe){$arg+=' -Probe'}
   if($English){$arg+=' -English'}
   Invoke-CommandInDesktopPackage -PackageFamilyName $p.PackageFamilyName -AppId App -Command "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -Args $arg -PreventBreakaway
   return
 }
 $exist=@(Get-CimInstance Win32_Process -Filter "Name='ChatGPT.exe'" | Where-Object {$_.ExecutablePath -eq $exe -and $_.CommandLine -notmatch '--type=' -and $_.CommandLine -like "*$ui*"})
 if($exist.Count){
   $w=Get-Process -Id $exist[0].ProcessId -ErrorAction SilentlyContinue
   if($w -and $w.MainWindowHandle -ne [IntPtr]::Zero){$sh=New-Object -ComObject WScript.Shell; $null=$sh.AppActivate($w.Id);return}
   throw (Msg '该路由仍在后台。请退出这套窗口后再启动；不要退出主 Codex。' 'This routed copy is still running in the background. Quit that copy before retrying; leave primary Codex open.')
 }
 $psi=[Diagnostics.ProcessStartInfo]::new()
 $psi.FileName=$exe; $psi.Arguments='--user-data-dir="'+$ui+'"'
 $psi.WorkingDirectory=$profile; $psi.UseShellExecute=$false
 foreach($k in 'OPENAI_API_KEY','CODEX_API_KEY','OPENAI_BASE_URL','SHENDUCAT_ROUTE_KEY'){$psi.EnvironmentVariables.Remove($k)}
 $psi.EnvironmentVariables['CODEX_HOME']=$home2
 $stored=$null
 if(!$Probe){
   $credentialRoot=Join-Path $env:LOCALAPPDATA 'ShenduCat\CodexMultiOpen\credentials'
   $stored=Read-RouteCredential (Split-Path -Leaf $profile) $destination $credentialRoot
   if($null -ne $stored){
      $psi.EnvironmentVariables['SHENDUCAT_ROUTE_KEY']=$stored
      $stored=$null
   }else{
   Add-Type -AssemblyName System.Windows.Forms
   Add-Type -AssemblyName System.Drawing
   $f=New-Object Windows.Forms.Form
   $f.Text=(Msg '神都猫 · 路由密钥' 'ShenduCat: route key');$f.StartPosition='CenterScreen';$f.ClientSize=[Drawing.Size]::new(455,132)
   $f.FormBorderStyle='FixedDialog';$f.MaximizeBox=$false;$f.MinimizeBox=$false
   $n=New-Object Windows.Forms.Label;$n.Text=(Msg "仅发送到 $destination；不保存密钥。" "Use once for $destination. This key is not saved.");$n.SetBounds(14,11,424,24)
   $key=New-Object Windows.Forms.TextBox;$key.UseSystemPasswordChar=$true;$key.SetBounds(14,43,424,27)
   $ok=New-Object Windows.Forms.Button;$ok.Text=(Msg '启动原版' 'Launch Codex');$ok.DialogResult='OK';$ok.SetBounds(240,85,97,29)
   $cancel=New-Object Windows.Forms.Button;$cancel.Text=(Msg '取消' 'Cancel');$cancel.DialogResult='Cancel';$cancel.SetBounds(342,85,96,29)
   $f.Controls.AddRange(@($n,$key,$ok,$cancel));$f.AcceptButton=$ok;$f.CancelButton=$cancel;$f.ActiveControl=$key
   if($f.ShowDialog() -ne 'OK'){$f.Dispose();return}
   if([string]::IsNullOrWhiteSpace($key.Text)){$f.Dispose();throw (Msg '没有输入密钥。' 'No API key was entered.')}
   $psi.EnvironmentVariables['SHENDUCAT_ROUTE_KEY']=$key.Text.Trim();$key.Clear();$f.Dispose()
 }
 }
 try{ $w=[Diagnostics.Process]::Start($psi); if(!$w){throw (Msg '原版 Codex 未能启动。' 'The original Codex desktop app did not launch.')} }
 finally{$psi.EnvironmentVariables.Remove('SHENDUCAT_ROUTE_KEY')}
}catch{
 if($Probe){throw}
 Add-Type -AssemblyName System.Windows.Forms
 [void][Windows.Forms.MessageBox]::Show($_.Exception.Message,(Msg '神都猫 · 路由 Codex' 'ShenduCat: routed Codex'))
}