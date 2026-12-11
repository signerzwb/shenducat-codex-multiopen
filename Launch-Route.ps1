param(
 [Parameter(Mandatory=$true)][string]$ProfileDir,
 [switch]$InPackage,
 [switch]$Probe,
 [switch]$English
)
$ErrorActionPreference='Stop'
function Msg([string]$zh,[string]$en){if($English){return $en};return $zh}
function Show-RouteMessage([string]$Body,[string]$Caption,[switch]$Confirm){
 Add-Type -AssemblyName System.Windows.Forms
 Add-Type -AssemblyName System.Drawing
 $dialog=New-Object Windows.Forms.Form
 try {
   $dialog.Text=$Caption; $dialog.StartPosition='CenterScreen'; $dialog.TopMost=$true
   $dialog.FormBorderStyle='FixedDialog'; $dialog.ShowInTaskbar=$true
   $dialog.MaximizeBox=$false; $dialog.MinimizeBox=$false
   $dialog.AutoSize=$true; $dialog.AutoSizeMode='GrowAndShrink'
   $panel=New-Object Windows.Forms.TableLayoutPanel
   $panel.AutoSize=$true; $panel.AutoSizeMode='GrowAndShrink'; $panel.ColumnCount=1
   $panel.Padding=[Windows.Forms.Padding]::new(18,14,18,14)
   $bodyLabel=New-Object Windows.Forms.Label
   $bodyLabel.AutoSize=$true; $bodyLabel.MaximumSize=[Drawing.Size]::new(480,0)
   $bodyLabel.Text=$Body; $bodyLabel.Margin=[Windows.Forms.Padding]::new(0,0,0,14)
   $buttons=New-Object Windows.Forms.FlowLayoutPanel
   $buttons.AutoSize=$true; $buttons.WrapContents=$false; $buttons.Anchor='Right'
   $cancel=New-Object Windows.Forms.Button
   $cancel.AutoSize=$true; $cancel.DialogResult='Cancel'
   $cancel.Text=if($Confirm){Msg '取消' 'Cancel'}else{Msg '确定' 'OK'}
   if($Confirm){
      $restart=New-Object Windows.Forms.Button
      $restart.AutoSize=$true; $restart.DialogResult='Yes'
      $restart.Text=Msg '结束并重启' 'End and restart'
      [void]$buttons.Controls.Add($restart)
   }
   [void]$buttons.Controls.Add($cancel)
   [void]$panel.Controls.Add($bodyLabel); [void]$panel.Controls.Add($buttons); [void]$dialog.Controls.Add($panel)
   $dialog.AcceptButton=$cancel; $dialog.CancelButton=$cancel; $dialog.ActiveControl=$cancel
   $dialog.Add_Shown({$this.Activate()})
   if($dialog.ShowDialog() -eq 'Yes'){return 6}
   return 7
 } finally {$dialog.Dispose()}
}
function Write-RouteText([string]$Path,[string]$Text){
 if(Test-Path -LiteralPath $Path){
   $i=Get-Item -LiteralPath $Path -Force
   if($i.PSIsContainer -or ($i.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw (Msg '路由模型文件不能是链接或目录。' 'A route model file cannot be a link or directory.')}
   if([IO.File]::ReadAllText($Path) -ceq $Text){return}
 }
 $tmp=$Path+'.'+[guid]::NewGuid().ToString('N')+'.tmp'
 try{
   [IO.File]::WriteAllText($tmp,$Text,[Text.UTF8Encoding]::new($false))
   if([IO.File]::Exists($Path)){[IO.File]::Replace($tmp,$Path,[NullString]::Value)}else{[IO.File]::Move($tmp,$Path)}
 } finally {if([IO.File]::Exists($tmp)){[IO.File]::Delete($tmp)}}
}
function Set-RouteModelCatalog([string]$Engine,[string]$HomeDir,[string]$ConfigPath,[string]$ConfigText){
 $modelRows=[regex]::Matches($ConfigText,'(?m)^model = "([A-Za-z0-9][A-Za-z0-9._:/-]{0,159})"\r?$')
 if($modelRows.Count -ne 1){throw (Msg '未找到唯一有效的路由模型 ID。' 'A single valid route model ID is required.')}
 $model=$modelRows[0].Groups[1].Value
 $key='model_catalog_json = "shenducat-route-models.json"'
 $catalogSetting=[regex]::Matches($ConfigText,'(?m)^\s*model_catalog_json\s*=[^\r\n]*')
 if($catalogSetting.Count -gt 1 -or ($catalogSetting.Count -eq 1 -and $catalogSetting[0].Value.Trim() -cne $key)){
   throw (Msg '路由已有其他模型目录，未覆盖。' 'This route already has a different model catalog. It was not overwritten.')
 }
 $args=[Diagnostics.ProcessStartInfo]::new()
 $args.FileName=$Engine;$args.Arguments='debug models --bundled';$args.UseShellExecute=$false
 $args.CreateNoWindow=$true;$args.RedirectStandardOutput=$true;$args.RedirectStandardError=$true
 $args.StandardOutputEncoding=[Text.Encoding]::UTF8
 $args.WorkingDirectory=$HomeDir;$args.EnvironmentVariables['CODEX_HOME']=$HomeDir
 foreach($x in 'OPENAI_API_KEY','CODEX_API_KEY','OPENAI_BASE_URL','SHENDUCAT_ROUTE_KEY'){$args.EnvironmentVariables.Remove($x)}
 $dump=[Diagnostics.Process]::Start($args)
 try{
  $o=$dump.StandardOutput.ReadToEndAsync();$e=$dump.StandardError.ReadToEndAsync()
  if(!$dump.WaitForExit(8000)){ $dump.Kill();throw (Msg '读取本机 Codex 模型模板超时。' 'Reading the installed Codex model template timed out.')}
  if($dump.ExitCode -ne 0){throw (Msg '此 Codex 版本不能读取本机模型模板，未启动路由。' 'This Codex build cannot read its bundled model template. The route was not launched.')}
  $doc=ConvertFrom-Json -InputObject ($o.GetAwaiter().GetResult())
 } finally {$dump.Dispose()}
 $template=@($doc.models | Where-Object {$_.slug -ceq $model} | Select-Object -First 1)
 if(!$template.Count){$template=@($doc.models | Where-Object {$_.visibility -eq 'list' -and $_.supported_in_api} | Select-Object -First 1)}
 if(!$template.Count -or !$template[0].slug){throw (Msg '没有可用的本机模型模板。' 'No compatible bundled model template was found.')}
 $row=$template[0]
 $row.slug=$model; $row.display_name=$model
 $row.description=Msg '神都猫启动器为此路由配置的 API 模型。' 'API model configured for this route in ShenduCat.'
 $row.visibility='list';$row.priority=0
 foreach($f in 'availability_nux','upgrade'){if($row.PSObject.Properties[$f]){$row.$f=$null}}
 foreach($f in 'service_tiers','additional_speed_tiers'){if($row.PSObject.Properties[$f]){$row.$f=@()}}
 $ctx=[regex]::Match($ConfigText,'(?m)^model_context_window = ([1-9][0-9]{0,8})\r?$')
 if($ctx.Success){
   $row.context_window=[int]$ctx.Groups[1].Value
   if($row.PSObject.Properties['max_context_window']){$row.max_context_window=$row.context_window}
 }
 if(!$ctx.Success -and $template[0].PSObject.Properties['context_window']){
   $row.context_window=[Math]::Min([int]$row.context_window,128000)
   if($row.PSObject.Properties['max_context_window']){$row.max_context_window=$row.context_window}
 }
 $dest=Join-Path $HomeDir 'shenducat-route-models.json'
 Write-RouteText $dest ((@{models=@($row)} | ConvertTo-Json -Depth 32 -Compress))
 if(!$catalogSetting.Count){Write-RouteText $ConfigPath ($key+[Environment]::NewLine+$ConfigText)}
}
function Test-RouteProcess($candidate,[string]$ExpectedExe,[string]$ExpectedUi){
 if(!$candidate -or $candidate.ExecutablePath -ne $ExpectedExe -or !$candidate.CommandLine){return $false}
 $dir=[regex]::Escape($ExpectedUi)
 return ($candidate.CommandLine -notmatch '(?:^|\s)--type=' -and
   $candidate.CommandLine -match ('(?:^|\s)(?:--user-data-dir='+$dir+'|"--user-data-dir='+$dir+'"|--user-data-dir="'+$dir+'")(?=\s|$)'))
}
function Get-RouteProcess([string]$ExpectedExe,[string]$ExpectedUi){
 Get-CimInstance Win32_Process -Filter "Name='ChatGPT.exe'" |
   Where-Object {Test-RouteProcess $_ $ExpectedExe $ExpectedUi}
}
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
 $exist=@(Get-RouteProcess $exe $ui)
 if($exist.Count -gt 1){throw (Msg '检测到多个本路由进程。为避免误关，已取消启动。' 'More than one process matches this route. Launch canceled for safety.')}
 if($exist.Count -eq 1){
   $found=$exist[0]
   $w=Get-Process -Id $found.ProcessId -ErrorAction SilentlyContinue
   if($w -and !$w.HasExited -and $w.MainWindowHandle -ne [IntPtr]::Zero){
     $sh=New-Object -ComObject WScript.Shell; $null=$sh.AppActivate($w.Id);return
   }
   $busy=(Msg '这个路由版还在后台运行，但没有窗口。结束它并重新启动？这可能中断路由版正在执行的任务，不会关闭主 Codex 或其他路由。选「否」则保持现状。' 'This route is running without a window. End it and restart? This can interrupt work on this route. Primary Codex and other routes will stay open. Choose No to leave everything running.')
   if($Probe){throw $busy}
   Add-Type -AssemblyName System.Windows.Forms
   if((Show-RouteMessage $busy (Msg '神都猫 · 重启当前路由？' 'ShenduCat: restart this route?') -Confirm) -ne 6){return}
   $now=@(Get-RouteProcess $exe $ui)
   if($now.Count -gt 0){
     $live=$now[0]
     if($now.Count -ne 1 -or $live.ProcessId -ne $found.ProcessId -or $live.CreationDate -ne $found.CreationDate){
       throw (Msg '该路由的进程已变化。没有结束任何进程，请再点一次启动。' 'The route process changed. No process was stopped. Click Launch again.')
     }
     $w=Get-Process -Id $live.ProcessId -ErrorAction Stop
     $null=$w.Handle
     $identity=Get-CimInstance Win32_Process -Filter ("ProcessId="+$live.ProcessId)
     if($w.HasExited -or !(Test-RouteProcess $identity $exe $ui) -or $identity.CreationDate -ne $live.CreationDate -or $w.MainWindowHandle -ne [IntPtr]::Zero){
       throw (Msg '该路由的状态已变化。没有结束任何进程，请再点一次启动。' 'The route state changed. No process was stopped. Click Launch again.')
     }
     $w.Kill()
     if(!$w.WaitForExit(8000)){throw (Msg '后台进程还未退出，已取消启动。' 'The background process has not exited. Launch canceled.')}
   }
   if(@(Get-RouteProcess $exe $ui).Count){throw (Msg '该路由仍在运行，已取消重复启动。' 'This route is still running. Duplicate launch canceled.')}
 }
 Set-RouteModelCatalog (Join-Path $p.InstallLocation 'app\resources\codex.exe') $home2 $cfg $route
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
   $f.TopMost=$true; $f.FormBorderStyle='FixedDialog';$f.MaximizeBox=$false;$f.MinimizeBox=$false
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
 [void](Show-RouteMessage $_.Exception.Message (Msg '神都猫 · 路由 Codex' 'ShenduCat: routed Codex'))
}