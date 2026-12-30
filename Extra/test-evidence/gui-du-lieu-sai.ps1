# Gửi dữ liệu sai vào Load Balancer và đối chiếu mã lỗi với đặc tả giao thức v1.0 (mục 2 đến 5).
# Chạy khi Load Balancer và ít nhất một Backend đang mở:
#   powershell -ExecutionPolicy Bypass -File gui-du-lieu-sai.ps1
# Địa chỉ Load Balancer lấy từ Code/config/client.local.json, không có thì dùng client.sample.json.
param([string]$ConfigDir = (Join-Path $PSScriptRoot '../../Code/config'))

$ErrorActionPreference = 'Stop'
$file = Join-Path $ConfigDir 'client.local.json'
if (-not (Test-Path $file)) { $file = Join-Path $ConfigDir 'client.sample.json' }
$config = Get-Content $file -Raw -Encoding UTF8 | ConvertFrom-Json

function New-Header([long]$length) {
    [byte[]]@((($length -shr 24) -band 255), (($length -shr 16) -band 255), (($length -shr 8) -band 255), ($length -band 255))
}

function New-Frame([byte[]]$body) { [byte[]]((New-Header $body.Length) + $body) }

function New-JsonFrame([string]$json) { New-Frame ([Text.Encoding]::UTF8.GetBytes($json)) }

# Đọc đủ $count byte. Trả $null nếu Load Balancer đóng kết nối trước.
function Read-Bytes($stream, [int]$count) {
    $buffer = New-Object byte[] $count
    $read = 0
    while ($read -lt $count) {
        $n = $stream.Read($buffer, $read, $count - $read)
        if ($n -eq 0) { return $null }
        $read += $n
    }
    return , $buffer
}

# Gửi các byte thô và trả về mã nhận được: OK, mã lỗi, hoặc CLOSED.
function Send-Raw([byte[]]$data, [bool]$endSend) {
    $client = New-Object Net.Sockets.TcpClient
    try {
        if (-not $client.ConnectAsync($config.lbHost, $config.lbPort).Wait($config.connectMs)) { return 'CONNECT_TIMEOUT' }
        $stream = $client.GetStream()
        $stream.ReadTimeout = $config.readTimeoutMs
        $stream.WriteTimeout = $config.connectMs
        $stream.Write($data, 0, $data.Length)
        if ($endSend) { $client.Client.Shutdown([Net.Sockets.SocketShutdown]::Send) }

        $header = Read-Bytes $stream 4
        if ($null -eq $header) { return 'CLOSED' }
        $length = ([int]$header[0] -shl 24) -bor ([int]$header[1] -shl 16) -bor ([int]$header[2] -shl 8) -bor [int]$header[3]
        if ($length -le 0 -or $length -gt $config.maxMessageBytes) { return 'BAD_REPLY' }
        $body = Read-Bytes $stream $length
        if ($null -eq $body) { return 'BAD_REPLY' }
        $reply = [Text.Encoding]::UTF8.GetString($body) | ConvertFrom-Json
        if ($reply.type -eq 'RESPONSE') { return $reply.status }
        return $reply.code
    }
    catch { return 'EXCEPTION: ' + $_.Exception.GetBaseException().Message }
    finally { $client.Dispose() }
}

$valid = '{"type":"REQUEST","id":"sai-000001","op":"ECHO","payload":{"text":"xin chao"}}'
$long = 'a' * 1025
$cases = @(
    @('Request đúng, trước khi thử', (New-JsonFrame $valid), 'OK'),
    @('Độ dài gói bằng 0', (New-Header 0), 'INVALID_FRAME'),
    @('Độ dài vượt maxMessageBytes', (New-Header ($config.maxMessageBytes + 1)), 'INVALID_FRAME'),
    @('4 byte đầu của gói HTTP ("GET ")', ([Text.Encoding]::ASCII.GetBytes('GET ')), 'INVALID_FRAME'),
    @('Khai 100 byte, gửi 10 byte rồi ngắt', ([byte[]]((New-Header 100) + (New-Object byte[] 10))), 'INVALID_FRAME', $true),
    @('Khai 100 byte rồi im lặng', (New-Header 100), 'CLOSED'),
    @('Không phải JSON', (New-JsonFrame '{abc'), 'INVALID_JSON'),
    @('Byte không phải UTF-8', (New-Frame ([byte[]]@(0xFF, 0xFE, 0xFD))), 'INVALID_JSON'),
    @('JSON là mảng, không phải object', (New-JsonFrame '[1,2]'), 'INVALID_REQUEST'),
    @('Thiếu id', (New-JsonFrame '{"type":"REQUEST","op":"ECHO","payload":{"text":"a"}}'), 'INVALID_REQUEST'),
    @('Type lạ', (New-JsonFrame '{"type":"HELLO","id":"sai-000002"}'), 'INVALID_REQUEST'),
    @('Thiếu payload', (New-JsonFrame '{"type":"REQUEST","id":"sai-000003","op":"ECHO"}'), 'INVALID_REQUEST'),
    @('Op lạ (SORT)', (New-JsonFrame '{"type":"REQUEST","id":"sai-000004","op":"SORT","payload":{}}'), 'UNKNOWN_OP'),
    @('ECHO text là số', (New-JsonFrame '{"type":"REQUEST","id":"sai-000005","op":"ECHO","payload":{"text":5}}'), 'INVALID_REQUEST'),
    @('ECHO text dài 1025 ký tự', (New-JsonFrame ('{"type":"REQUEST","id":"sai-000006","op":"ECHO","payload":{"text":"' + $long + '"}}')), 'INVALID_REQUEST'),
    @('COMPUTE n = 0', (New-JsonFrame '{"type":"REQUEST","id":"sai-000007","op":"COMPUTE","payload":{"n":0}}'), 'INVALID_REQUEST'),
    @('DELAY ms = 3001', (New-JsonFrame '{"type":"REQUEST","id":"sai-000008","op":"DELAY","payload":{"ms":3001}}'), 'INVALID_REQUEST'),
    @('Request đúng, sau khi thử', (New-JsonFrame $valid), 'OK')
)

$passed = 0
$lines = @("Thời điểm: $(Get-Date -Format 'yyyy-MM-ddTHH:mm:sszzz')", "Load Balancer: $($config.lbHost):$($config.lbPort)", '')
foreach ($case in $cases) {
    $actual = Send-Raw $case[1] ($case.Count -gt 3)
    $mark = 'SAI'
    if ($actual -eq $case[2]) { $mark = 'ĐẠT'; $passed++ }
    $line = '{0} | {1} | mong đợi {2} | nhận {3}' -f $mark, $case[0], $case[2], $actual
    Write-Host $line
    $lines += $line
}

$summary = "Kết quả: $passed/$($cases.Count) đạt"
Write-Host $summary
$lines += @('', $summary)
$out = Join-Path $PSScriptRoot "du-lieu-sai-$(Get-Date -Format 'yyyyMMdd-HHmmss').txt"
[IO.File]::WriteAllLines($out, [string[]]$lines, (New-Object Text.UTF8Encoding $true))
Write-Host "Đã lưu: $out"
if ($passed -ne $cases.Count) { exit 1 }
