# Đọc và bấm app Windows bản thử qua UI Automation, không chiếm chuột. Chỉ nhận tiến trình trong thư mục relcheck.
param([string]$do='ls',[string]$arg='',[string]$val='')
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
Add-Type @'
using System;using System.Runtime.InteropServices;
public class W{[DllImport("user32.dll")]public static extern bool PrintWindow(IntPtr h,IntPtr d,uint f);
[DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out R r);public struct R{public int L,T,Rt,B;}
[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();}
'@
[void][W]::SetProcessDPIAware()
[Console]::OutputEncoding=[Text.Encoding]::UTF8
$p=Get-Process VinaFlash.Mobile -EA SilentlyContinue | ? { $_.Path -like '*relcheck*' } | select -First 1
if(!$p){'KHONG CHAY';exit 1}
$h=$p.MainWindowHandle
$root=[Windows.Automation.AutomationElement]::FromHandle($h)
$all=$root.FindAll('Descendants',[Windows.Automation.Condition]::TrueCondition)
function Pats($e){($e.GetSupportedPatterns()|%{$_.ProgrammaticName -replace 'PatternIdentifiers.Pattern',''}) -join ','}
switch($do){
 'ls'{ foreach($e in $all){ if($e.Current.Name -and !$e.Current.IsOffscreen){ "$($e.Current.ControlType.ProgrammaticName -replace 'ControlType.','')|$($e.Current.Name)|$(Pats $e)" } elseif($e.Current.ControlType.ProgrammaticName -match 'Edit'){ "Edit||$(Pats $e)" } } }
 'tap'{ $hits=@($all|?{$_.Current.Name -eq $arg}); if(!$hits){$hits=@($all|?{$_.Current.Name -like "*$arg*"})}
   $ok=$false; foreach($e in $hits){ $x=$e; for($i=0;$i -lt 5 -and $x;$i++){ $o=$null; if($x.TryGetCurrentPattern([Windows.Automation.InvokePattern]::Pattern,[ref]$o)){ $o.Invoke();$ok=$true;break }; if($x.TryGetCurrentPattern([Windows.Automation.TogglePattern]::Pattern,[ref]$o)){ $o.Toggle();$ok=$true;break }; $x=[Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($x)}; if($ok){break} }
   "tap $arg : $ok" }
 'set'{ $ed=@($all|?{$_.Current.ControlType.ProgrammaticName -match 'Edit'})[[int]$arg]; $o=$ed.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern); $o.SetValue($val); 'set' }
 'shot'{ $r=New-Object W+R;[void][W]::GetWindowRect($h,[ref]$r);$b=New-Object Drawing.Bitmap ($r.Rt-$r.L),($r.B-$r.T);$g=[Drawing.Graphics]::FromImage($b);$d=$g.GetHdc();[void][W]::PrintWindow($h,$d,2);$g.ReleaseHdc($d);$b.Save($arg,[Drawing.Imaging.ImageFormat]::Png);"$($b.Width)x$($b.Height)" }
}
