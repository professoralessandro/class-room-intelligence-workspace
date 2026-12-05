# Teste funcional da API do Class Room Intelligence.
$ErrorActionPreference = 'Stop'
$base = 'http://localhost:5099/api'
$ok = 0; $fail = 0
function Check($nome, $cond, $detalhe = '') {
    if ($cond) { Write-Host "  OK    $nome" -ForegroundColor Green; $script:ok++ }
    else { Write-Host "  FALHA $nome $detalhe" -ForegroundColor Red; $script:fail++ }
}

Write-Host "`n=== 1. LOGIN ADMIN ===" -ForegroundColor Cyan
$login = Invoke-RestMethod -Uri "$base/auth/login" -Method Post -ContentType 'application/json' -Body (@{
    email = 'admin@classroom.local'; senha = 'ClassRoom-Admin-2026!'
} | ConvertTo-Json)
Check 'login retornou token' ($login.token.Length -gt 50)
Check 'perfil ADMIN' ($login.perfil -eq 'ADMIN')
$H = @{ Authorization = "Bearer $($login.token)" }

Write-Host "`n=== 2. PROJETO ===" -ForegroundColor Cyan
$proj = Invoke-RestMethod -Uri "$base/projetos" -Method Post -Headers $H -ContentType 'application/json' -Body (@{
    nome = "Projeto Teste $(Get-Random)"; descricao = 'Criado pelo teste automatico'
} | ConvertTo-Json)
Check 'projeto criado' ($proj.id -gt 0)
$lista = Invoke-RestMethod -Uri "$base/projetos" -Headers $H
Check 'projeto aparece na lista' ($lista.Count -ge 1)

Write-Host "`n=== 3. CLASSE ===" -ForegroundColor Cyan
$classe = Invoke-RestMethod -Uri "$base/classes" -Method Post -Headers $H -ContentType 'application/json' -Body (@{
    projetoId = $proj.id; nome = 'Turma A'; ano = '2026'; semestre = '1'
} | ConvertTo-Json)
Check 'classe criada' ($classe.id -gt 0)

Write-Host "`n=== 4. AULA com material ===" -ForegroundColor Cyan
$data = (Get-Date).Date.AddDays(2).ToString('yyyy-MM-dd')
$aula = Invoke-RestMethod -Uri "$base/aulas" -Method Post -Headers $H -ContentType 'application/json' -Body (@{
    classeId = $classe.id
    titulo = 'Introducao a algebra'
    conteudo = 'Nesta aula veremos equacoes de primeiro grau.'
    dataAula = $data
    alunosDestinatarios = @()
    materiais = @(
        @{ tipo = 'Youtube'; urlExterna = 'https://youtu.be/abc123'; titulo = 'Videoaula' },
        @{ tipo = 'Pdf'; arquivoFileId = [guid]::NewGuid().ToString(); titulo = 'Lista 1' }
    )
} | ConvertTo-Json -Depth 5)
Check 'aula criada' ($aula.id -gt 0)
Check 'aula para turma inteira' ($aula.paraTurmaInteira -eq $true)
Check '2 materiais' ($aula.materiais.Count -eq 2)

Write-Host "`n=== 5. REGRA: material sem conteudo -> 400 ===" -ForegroundColor Cyan
$status = 0
try {
    Invoke-RestMethod -Uri "$base/aulas" -Method Post -Headers $H -ContentType 'application/json' -Body (@{
        classeId = $classe.id; titulo = 'Ruim'; conteudo = 'x'
        dataAula = (Get-Date).Date.AddDays(9).ToString('yyyy-MM-dd')
        alunosDestinatarios = @()
        materiais = @(@{ tipo = 'Pdf'; titulo = 'sem nada' })
    } | ConvertTo-Json -Depth 5) | Out-Null
} catch { $status = [int]$_.Exception.Response.StatusCode }
Check 'material sem conteudo = 400' ($status -eq 400) "(obtido $status)"

Write-Host "`n=== 6. REGRA: data duplicada -> 409 ===" -ForegroundColor Cyan
$status = 0
try {
    Invoke-RestMethod -Uri "$base/aulas" -Method Post -Headers $H -ContentType 'application/json' -Body (@{
        classeId = $classe.id; titulo = 'Outra'; conteudo = 'x'; dataAula = $data
        alunosDestinatarios = @(); materiais = @()
    } | ConvertTo-Json -Depth 5) | Out-Null
} catch { $status = [int]$_.Exception.Response.StatusCode }
Check 'data duplicada = 409' ($status -eq 409) "(obtido $status)"

Write-Host "`n=== 7. CALENDARIO ===" -ForegroundColor Cyan
$d = Get-Date $data
$cal = Invoke-RestMethod -Uri "$base/aulas/calendario?classeId=$($classe.id)&ano=$($d.Year)&mes=$($d.Month)" -Headers $H
Check 'calendario tem a aula' ($cal.Count -ge 1)

Write-Host "`n=== 8. COMENTARIO ===" -ForegroundColor Cyan
$c = Invoke-RestMethod -Uri "$base/aulas/$($aula.id)/comentarios" -Method Post -Headers $H -ContentType 'application/json' -Body (@{
    texto = 'Observacao privada do professor'; visibilidade = 'Privado'
} | ConvertTo-Json)
Check 'comentario criado' ($c.id -gt 0)
Check 'visibilidade privada' ($c.visibilidade -eq 'Privado' -or $c.visibilidade -eq 2)
$listaC = Invoke-RestMethod -Uri "$base/aulas/$($aula.id)/comentarios" -Headers $H
Check 'professor ve o privado' ($listaC.Count -ge 1)

Write-Host "`n=== 9. SEM TOKEN -> 401 ===" -ForegroundColor Cyan
$status = 0
try { Invoke-RestMethod -Uri "$base/projetos" | Out-Null } catch { $status = [int]$_.Exception.Response.StatusCode }
Check 'sem token = 401' ($status -eq 401) "(obtido $status)"

Write-Host "`nRESULTADO: $ok passaram, $fail falharam" -ForegroundColor $(if ($fail -eq 0) { 'Green' } else { 'Red' })
if ($fail -gt 0) { exit 1 }
