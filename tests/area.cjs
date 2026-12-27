// A área livre do Windows (o que um app maximizado ocupa) termina antes da dock?
const r = require('child_process').execFileSync('powershell', ['-NoProfile', '-Command', 'Add-Type -AssemblyName System.Windows.Forms; $s=[Windows.Forms.Screen]::PrimaryScreen; "$($s.Bounds.Bottom - $s.WorkingArea.Bottom) $($s.WorkingArea.Top)"']).toString().trim().split(' ').map(Number);
console.error('embaixo:', r[0], 'em cima:', r[1]); console.log(Math.abs(r[0] - 62) <= 2 && r[1] === 0 ? 'ok' : 'não');
