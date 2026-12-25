# QA CRI-012 (tipos de dossie) -- API real do docker compose em :5109.
# Cria (se nao existir) um professor, um aluno, um curso de CANTO e um de
# TECLADO, e valida o fluxo "Novo dossie":
#   - tipos disponiveis (hoje so VOCAL)
#   - aluno em 1 curso de canto -> 1 opcao (VOCAL), ja selecionada
#   - aluno em canto + teclado -> continua 1 opcao (teclado nao tem tipo disponivel)
#   - criar dossie pelo tipo VOCAL -> 201 e tipoCodigo=VOCAL
#   - criar dossie de teclado -> 400 (nao liberado)
$ErrorActionPreference = 'Stop'
$api = 'http://127.0.0.1:5109'
$sufixo = [Guid]::NewGuid().ToString('N').Substring(0, 8)

function PostJson($url, $obj, $token) {
    $tmp = Join-Path $env:TEMP ("qa-" + [Guid]::NewGuid().ToString('N') + ".json")
    [System.IO.File]::WriteAllText($tmp, ($obj | ConvertTo-Json -Depth 8 -Compress))
    $args = @('-s', '-w', "`n%{http_code}", '-X', 'POST', $url, '-H', 'Content-Type: application/json; charset=utf-8', '--data-binary', "@$tmp")
    if ($token) { $args += @('-H', "Authorization: Bearer $token") }
    $out = & curl.exe @args
    Remove-Item $tmp -ErrorAction SilentlyContinue
    $linhas = $out -split "`n"
    $status = [int]$linhas[-1].Trim()
    $corpo = ($linhas[0..($linhas.Length - 2)] -join "`n")
    return @{ Status = $status; Corpo = $corpo }
}
function GetJson($url, $token) {
    $out = & curl.exe -s -w "`n%{http_code}" $url -H "Authorization: Bearer $token"
    $linhas = $out -split "`n"
    $status = [int]$linhas[-1].Trim()
    $corpo = ($linhas[0..($linhas.Length - 2)] -join "`n")
    return @{ Status = $status; Corpo = $corpo }
}

# ---- admin ----
$envLines = Get-Content (Join-Path $PSScriptRoot '..\.env')
$emailAdmin = (($envLines | Where-Object { $_ -like 'BOOTSTRAP_ADMIN_EMAIL=*' }) -split '=', 2)[1].Trim()
$senhaAdmin = (($envLines | Where-Object { $_ -like 'BOOTSTRAP_ADMIN_PASSWORD=*' }) -split '=', 2)[1].Trim()
$login = PostJson "$api/api/auth/login" @{ email = $emailAdmin; senha = $senhaAdmin } $null
if ($login.Status -ne 200) { throw "login admin falhou: $($login.Status) $($login.Corpo)" }
$admin = ($login.Corpo | ConvertFrom-Json).token

# ---- professor ----
$profEmail = "qa.prof.$sufixo@teste.local"
$prof = PostJson "$api/api/usuarios" @{ nome = "Prof QA $sufixo"; email = $profEmail; senha = 'Senha@123456'; perfil = 'PROFESSOR'; projetoIds = @() } $admin
if ($prof.Status -ne 200 -and $prof.Status -ne 201) { throw "criar professor: $($prof.Status) $($prof.Corpo)" }
$profId = ($prof.Corpo | ConvertFrom-Json).id

# ---- login do professor (dono dos cursos, via token) ----
$loginProfEarly = PostJson "$api/api/auth/login" @{ email = $profEmail; senha = 'Senha@123456' } $null
if ($loginProfEarly.Status -ne 200) { throw "login professor: $($loginProfEarly.Status) $($loginProfEarly.Corpo)" }
$profTokenEarly = ($loginProfEarly.Corpo | ConvertFrom-Json).token

# ---- cursos (CANTO e TECLADO) DO PROFESSOR ----
$canto = PostJson "$api/api/projetos" @{ nome = "Canto QA $sufixo"; categoria = 'Canto' } $profTokenEarly
if ($canto.Status -ne 200 -and $canto.Status -ne 201) { throw "criar canto: $($canto.Status) $($canto.Corpo)" }
$cantoId = ($canto.Corpo | ConvertFrom-Json).id

$teclado = PostJson "$api/api/projetos" @{ nome = "Teclado QA $sufixo"; categoria = 'Teclado' } $profTokenEarly
if ($teclado.Status -ne 200 -and $teclado.Status -ne 201) { throw "criar teclado: $($teclado.Status) $($teclado.Corpo)" }
$tecladoId = ($teclado.Corpo | ConvertFrom-Json).id

# ---- aluno nos DOIS cursos ----
$alunoEmail = "qa.aluno.$sufixo@teste.local"
$aluno = PostJson "$api/api/usuarios" @{ nome = "Aluno QA $sufixo"; email = $alunoEmail; senha = 'Senha@123456'; perfil = 'ALUNO'; projetoIds = @($cantoId, $tecladoId) } $admin
if ($aluno.Status -ne 200 -and $aluno.Status -ne 201) { throw "criar aluno: $($aluno.Status) $($aluno.Corpo)" }
$alunoId = ($aluno.Corpo | ConvertFrom-Json).id

# ---- professor ja logado acima (dono dos cursos) ----
$profToken = $profTokenEarly

$r = [ordered]@{}

# 1) tipos
$tipos = GetJson "$api/api/dossies-vocais/tipos?somenteDisponiveis=false" $profToken
$r.tiposStatus = $tipos.Status
$r.tipos = (($tipos.Corpo | ConvertFrom-Json) | ForEach-Object { "$($_.codigo):$($_.disponivel)" }) -join ', '

# 2) disponibilidade do aluno (canto + teclado)
$disp = GetJson "$api/api/dossies-vocais/aluno/$alunoId" $profToken
$d = $disp.Corpo | ConvertFrom-Json
$r.dispStatus = $disp.Status
$r.dossieLiberado = $d.dossieLiberado
$r.qtdOpcoes = $d.opcoes.Count
$r.opcoes = ($d.opcoes | ForEach-Object { "$($_.tipoCodigo)@$($_.projetoNome)" }) -join ' | '
$r.tecladoTemOpcao = @($d.opcoes | Where-Object { $_.projetoId -eq $tecladoId }).Count -gt 0

# 3) criar dossie VOCAL no curso de canto
$vocal = @($tipos.Corpo | ConvertFrom-Json | Where-Object { $_.codigo -eq 'VOCAL' })[0]
$cria = PostJson "$api/api/dossies-vocais" @{ alunoId = $alunoId; projetoId = $cantoId; dossieTipoId = $vocal.id } $profToken
$r.criarVocalStatus = $cria.Status
$criado = $cria.Corpo | ConvertFrom-Json
$r.criarVocalTipo = "$($criado.tipoCodigo) / $($criado.tipoNome)"
$r.criarVocalId = $criado.id

# 4) tentar criar no curso de teclado -> 400 (tipo nao disponivel)
$criaTeclado = PostJson "$api/api/dossies-vocais" @{ alunoId = $alunoId; projetoId = $tecladoId } $profToken
$r.criarTecladoStatus = $criaTeclado.Status
$r.criarTecladoMsg = (($criaTeclado.Corpo | ConvertFrom-Json).detail) -replace '\s+', ' '

# 5) disponibilidade agora: opcao de canto ja tem dossieId
$disp2 = (GetJson "$api/api/dossies-vocais/aluno/$alunoId" $profToken).Corpo | ConvertFrom-Json
$r.opcaoComDossie = @($disp2.opcoes | Where-Object { $_.dossieId }).Count

# 6) aluno nao ve o dossie (403)
$loginAluno = PostJson "$api/api/auth/login" @{ email = $alunoEmail; senha = 'Senha@123456' } $null
$alunoToken = ($loginAluno.Corpo | ConvertFrom-Json).token
$alunoTentando = GetJson "$api/api/dossies-vocais/$($criado.id)" $alunoToken
$r.alunoLeDossieStatus = $alunoTentando.Status

$r | ConvertTo-Json -Depth 6
