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
[Console]::InputEncoding=[Text.Encoding]::UTF8
function Pats($e){($e.GetSupportedPatterns()|%{$_.ProgrammaticName -replace 'PatternIdentifiers.Pattern',''}) -join ','}
function Run([string]$do,[string]$arg,[string]$val){
$p=Get-Process VinaFlash.Mobile -EA SilentlyContinue | ? { $_.Path -like "*$(if($env:VF_KHO){$env:VF_KHO}else{'relcheck'})*" } | select -First 1
if(!$p){'KHONG CHAY';return}
$h=$p.MainWindowHandle
if($h -eq 0){'CHUA CO CUA SO';return}
$root=[Windows.Automation.AutomationElement]::FromHandle($h)
$all=if($do -ne 'co'){$root.FindAll('Descendants',[Windows.Automation.Condition]::TrueCondition)}
switch($do){
 'ls'{ foreach($e in $all){ if($e.Current.Name -and !$e.Current.IsOffscreen){ "$($e.Current.ControlType.ProgrammaticName -replace 'ControlType.','')|$($e.Current.Name)|$(Pats $e)" } elseif($e.Current.ControlType.ProgrammaticName -match 'Edit'){ "Edit||$(Pats $e)" } } }
 'xem'{ foreach($e in $all){ if($e.Current.AutomationId -eq $arg){ $e.Current.Name } } }
 'cuon'{ $o=$null; $hit=$null; foreach($e in $all){ if($e.TryGetCurrentPattern([Windows.Automation.ScrollPattern]::Pattern,[ref]$o) -and $o.Current.VerticallyScrollable){ $hit=$o } }; if($hit){ $hit.SetScrollPercent(-1,[double]$arg); 'cuon' } else { 'KHONG CUON DUOC' } }
 'ids'{ foreach($e in $all){ $c=$e.Current; if(!$c.IsOffscreen){ "$($c.ControlType.ProgrammaticName -replace 'ControlType.','')|$($c.AutomationId)|$($c.Name)" } } }
 'tap'{ $hits=@($all|?{$_.Current.AutomationId -eq $arg -or $_.Current.Name -eq $arg}); if(!$hits){$hits=@($all|?{$_.Current.Name -like "*$arg*"})}; if($val -eq 'cuoi'){[array]::Reverse($hits)}
   $ok=$false; foreach($e in $hits){ $x=$e; for($i=0;$i -lt 5 -and $x;$i++){ $o=$null; if($x.TryGetCurrentPattern([Windows.Automation.InvokePattern]::Pattern,[ref]$o)){ $o.Invoke();$ok=$true;break }; if($x.TryGetCurrentPattern([Windows.Automation.TogglePattern]::Pattern,[ref]$o)){ $o.Toggle();$ok=$true;break }; $x=[Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($x)}; if($ok){break} }
   "tap $arg : $ok" }
 'set'{ $es=@($all|?{$_.Current.ControlType.ProgrammaticName -match 'Edit'}); $ed=if($arg -match '^\d+$'){$es[[int]$arg]}else{$es|?{$_.Current.AutomationId -eq $arg}|select -First 1}; if(!$ed){'KHONG THAY O';return}; $o=$ed.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern); $o.SetValue($val); 'set' }
 'co'{ $c=New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::NameProperty),$arg; [bool]$root.FindFirst('Descendants',$c) }
 'focus'{ $e=$all|?{$_.Current.AutomationId -eq $arg -or $_.Current.Name -eq $arg}|select -First 1; if($e){ $e.SetFocus(); 'focus' } else { 'KHONG THAY' } }
 'dangchon'{ $c=[Windows.Automation.AutomationElement]::FocusedElement.Current; if($c.ProcessId -eq $p.Id){ $b=$c.BoundingRectangle; "$($c.ControlType.ProgrammaticName -replace 'ControlType.','')|$($c.AutomationId)|$($c.Name)|$([int]$b.X),$([int]$b.Y),$([int]$b.Width),$([int]$b.Height)" } else { 'NGOAI APP' } }
 'cay'{ foreach($e in $all){ $c=$e.Current; $b=$c.BoundingRectangle; "$($c.ControlType.ProgrammaticName -replace 'ControlType.','')|$($c.AutomationId)|$($c.Name)|$($c.IsKeyboardFocusable)|$($c.IsOffscreen)|$($c.ClassName)|$(Pats $e)" } }
 'shot'{ $r=New-Object W+R;[void][W]::GetWindowRect($h,[ref]$r);$b=New-Object Drawing.Bitmap ($r.Rt-$r.L),($r.B-$r.T);$g=[Drawing.Graphics]::FromImage($b);$d=$g.GetHdc();[void][W]::PrintWindow($h,$d,2);$g.ReleaseHdc($d);$b.Save($arg,[Drawing.Imaging.ImageFormat]::Png);"$($b.Width)x$($b.Height)" }
}
}
if($do -ne 'may'){ Run $do $arg $val; exit }
# "may": chạy mãi, mỗi dòng vào là một mảng JSON [lệnh, chữ, giá trị], trả các dòng rồi một dòng HET
while($null -ne ($line=[Console]::In.ReadLine())){
 $c=ConvertFrom-Json $line
 try{ Run $c[0] $c[1] $c[2] | % { [Console]::Out.WriteLine($_) } }catch{ [Console]::Out.WriteLine("LOI $($_.Exception.Message)") }
 [Console]::Out.WriteLine('HET'); [Console]::Out.Flush()
}
