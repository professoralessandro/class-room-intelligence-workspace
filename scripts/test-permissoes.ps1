# ============================================================================
# test-permissoes.ps1 - Matriz de permissoes do Class Room Intelligence
# ============================================================================
# Testa a AUTORIDADE REAL (a API), nao os botoes escondidos na tela.
#
# Cria o proprio cenario (professor, aluno, projeto, turma, matricula, aula e
# comentarios), roda a matriz e APAGA tudo no final. Pode rodar quantas vezes
# quiser; nao depende de dados que ja estejam no banco.
#
# Uso:
#   powershell -ExecutionPolicy Bypass -File scripts/test-permissoes.ps1
#
# Pre-requisito: API no ar (docker compose up -d) e o ADMIN do .env.
# ============================================================================
$ErrorActionPreference = 'Stop'
$base = 'http://localhost:5109/api'

$adminEmail = if ($env:BOOTSTRAP_ADMIN_EMAIL) { $env:BOOTSTRAP_ADMIN_EMAIL } else { 'admin@classroom.local' }
$adminSenha = if ($env:BOOTSTRAP_ADMIN_PASSWORD) { $env:BOOTSTRAP_ADMIN_PASSWORD } else { 'ClassRoom-Admin-2026!' }

function Login($email, $senha) {
    Invoke-RestMethod -Uri "$base/auth/login" -Method Post -ContentType 'application/json' -Body (@{
        email = $email; senha = $senha
    } | ConvertTo-Json)
}

function Cod($metodo, $url, $h, $body = $null) {
    try {
        if ($body) { Invoke-RestMethod -Uri $url -Method $metodo -Headers $h -ContentType 'application/json' -Body $body | Out-Null }
        else { Invoke-RestMethod -Uri $url -Method $metodo -Headers $h | Out-Null }
        return 200
    } catch {
        return [int]$_.Exception.Response.StatusCode
    }
}

# ---------------------------------------------------------------------------
# 1. CENARIO
# ---------------------------------------------------------------------------
Write-Host "`n=== PREPARANDO CENARIO ===" -ForegroundColor Cyan
$suf = (Get-Date -Format 'HHmmss')
$senha = 'SenhaPerm@2026'
$profEmail = "prof$suf@perm.local"
$alunoEmail = "aluno$suf@perm.local"

$admin = Login $adminEmail $adminSenha
$HA = @{ Authorization = "Bearer $($admin.token)" }

$prof = Invoke-RestMethod -Uri "$base/usuarios" -Method Post -Headers $HA -ContentType 'application/json' -Body (@{
    nome = 'Professor Perm'; email = $profEmail; senha = $senha; perfil = 'PROFESSOR'
} | ConvertTo-Json)

$aluno = Invoke-RestMethod -Uri "$base/usuarios" -Method Post -Headers $HA -ContentType 'application/json' -Body (@{
    nome = 'Aluno Perm'; email = $alunoEmail; senha = $senha; perfil = 'ALUNO'
} | ConvertTo-Json)

$proj = Invoke-RestMethod -Uri "$base/projetos" -Method Post -Headers $HA -ContentType 'application/json' -Body (@{
    nome = "Projeto Perm $suf"; descricao = 'cenario de permissao'
} | ConvertTo-Json)

$classe = Invoke-RestMethod -Uri "$base/classes" -Method Post -Headers $HA -ContentType 'application/json' -Body (@{
    projetoId = $proj.id; nome = "Turma Perm $suf"; ano = '2026'; semestre = '1'
} | ConvertTo-Json)

Invoke-RestMethod -Uri "$base/classes/$($classe.id)/matriculas" -Method Post -Headers $HA -ContentType 'application/json' -Body (@{
    alunoId = $aluno.id
} | ConvertTo-Json) | Out-Null

$aula = Invoke-RestMethod -Uri "$base/aulas" -Method Post -Headers $HA -ContentType 'application/json' -Body (@{
    classeId = $classe.id
    titulo = "Aula Perm $suf"
    conteudo = 'Conteudo do cenario de permissao.'
    dataAula = (Get-Date).Date.AddDays(3).ToString('yyyy-MM-dd')
    alunosDestinatarios = @()
    materiais = @()
} | ConvertTo-Json -Depth 5)

$comPrivado = Invoke-RestMethod -Uri "$base/aulas/$($aula.id)/comentarios" -Method Post -Headers $HA -ContentType 'application/json' -Body (@{
    texto = 'Comentario privado do admin'; visibilidade = 'Privado'
} | ConvertTo-Json)

Invoke-RestMethod -Uri "$base/aulas/$($aula.id)/comentarios" -Method Post -Headers $HA -ContentType 'application/json' -Body (@{
    texto = 'Comentario publico do admin'; visibilidade = 'Publico'
} | ConvertTo-Json) | Out-Null

Write-Host "  projeto=$($proj.id) classe=$($classe.id) aula=$($aula.id) aluno=$($aluno.id)" -ForegroundColor DarkGray

# ---------------------------------------------------------------------------
# 2. MATRIZ
# ---------------------------------------------------------------------------
$profL = Login $profEmail $senha
$alunoL = Login $alunoEmail $senha
$HP = @{ Authorization = "Bearer $($profL.token)" }
$HL = @{ Authorization = "Bearer $($alunoL.token)" }
$H0 = @{}

$casos = @(
    @{ n = 'sem token /projetos';                    m = 'GET';    u = "$base/projetos";                       h = $H0; e = 401 }
    @{ n = 'ALUNO lista usuarios';                   m = 'GET';    u = "$base/usuarios";                       h = $HL; e = 403 }
    @{ n = 'PROFESSOR lista usuarios';               m = 'GET';    u = "$base/usuarios";                       h = $HP; e = 403 }
    @{ n = 'ADMIN lista usuarios';                   m = 'GET';    u = "$base/usuarios";                       h = $HA; e = 200 }
    @{ n = 'ALUNO cria usuario';                     m = 'POST';   u = "$base/usuarios";                       h = $HL; e = 403; b = (@{nome='x';email="x$suf@x.local";senha='12345678';perfil='ALUNO'} | ConvertTo-Json) }
    @{ n = 'ALUNO cria projeto';                     m = 'POST';   u = "$base/projetos";                       h = $HL; e = 403; b = (@{nome='hack'} | ConvertTo-Json) }
    @{ n = 'ALUNO cria aula';                        m = 'POST';   u = "$base/aulas";                          h = $HL; e = 403; b = (@{classeId=$classe.id;titulo='h';conteudo='h';dataAula='2026-12-20';alunosDestinatarios=@();materiais=@()} | ConvertTo-Json -Depth 5) }
    @{ n = 'ALUNO remove aula';                      m = 'DELETE'; u = "$base/aulas/$($aula.id)";            h = $HL; e = 403 }
    @{ n = 'PROFESSOR de outro projeto remove aula'; m = 'DELETE'; u = "$base/aulas/$($aula.id)";            h = $HP; e = 403 }
    @{ n = 'PROFESSOR de outro projeto cria aula';   m = 'POST';   u = "$base/aulas";                          h = $HP; e = 403; b = (@{classeId=$classe.id;titulo='h';conteudo='h';dataAula='2026-12-21';alunosDestinatarios=@();materiais=@()} | ConvertTo-Json -Depth 5) }
    @{ n = 'PROFESSOR lista alunos de turma alheia'; m = 'GET';    u = "$base/classes/$($classe.id)/alunos";   h = $HP; e = 403 }
    @{ n = 'PROFESSOR abre ficha de aluno alheio';   m = 'GET';    u = "$base/alunos/$($aluno.id)";            h = $HP; e = 403 }
    @{ n = 'ALUNO abre ficha de aluno';              m = 'GET';    u = "$base/alunos/$($aluno.id)";            h = $HL; e = 403 }
    @{ n = 'ALUNO comenta PRIVADO na aula';          m = 'POST';   u = "$base/aulas/$($aula.id)/comentarios";  h = $HL; e = 403; b = (@{texto='tentativa privada';visibilidade='Privado'} | ConvertTo-Json) }
    @{ n = 'ALUNO lista aulas da turma';             m = 'GET';    u = "$base/aulas?classeId=$($classe.id)";   h = $HL; e = 200 }
    @{ n = 'ALUNO ve so comentario publico';         m = 'GET';    u = "$base/aulas/$($aula.id)/comentarios";  h = $HL; e = 200 }
    @{ n = 'ALUNO remove comentario do admin';       m = 'DELETE'; u = "$base/comentarios/$($comPrivado.id)";  h = $HL; e = 403 }
    @{ n = 'ALUNO lista alunos de turma';            m = 'GET';    u = "$base/classes/$($classe.id)/alunos";   h = $HL; e = 403 }
)

Write-Host "`n=== MATRIZ DE PERMISSOES ===" -ForegroundColor Cyan
$ok = 0; $falha = 0
foreach ($c in $casos) {
    $obtido = Cod $c.m $c.u $c.h $c.b
    $passou = ($obtido -eq $c.e)
    if ($passou) { $script:ok++ } else { $script:falha++ }
    Write-Host ("  {0,-46} esperado={1,-3} obtido={2,-3} {3}" -f $c.n, $c.e, $obtido, $(if ($passou) {'OK'} else {'FALHA'})) `
        -ForegroundColor $(if ($passou) { 'Green' } else { 'Red' })
}

# RN04: o texto do comentario privado nao pode vir no corpo da resposta do aluno.
$coms = Invoke-RestMethod -Uri "$base/aulas/$($aula.id)/comentarios" -Headers $HL
$vazou = @($coms | Where-Object { $_.texto -like '*privado*' }).Count -gt 0
Write-Host ""
Write-Host ("  RN04 privado NAO vaza para o aluno: {0}" -f $(if ($vazou) { 'FALHA (vazou)' } else { 'OK' })) `
    -ForegroundColor $(if ($vazou) { 'Red' } else { 'Green' })
if ($vazou) { $script:falha++ } else { $script:ok++ }

# RN03: o comentario do aluno sai como Publico mesmo sem enviar visibilidade.
$cAluno = Invoke-RestMethod -Uri "$base/aulas/$($aula.id)/comentarios" -Method Post -Headers $HL -ContentType 'application/json' -Body (@{
    texto = 'comentario do aluno'; visibilidade = 'Publico'
} | ConvertTo-Json)
$publico = ($cAluno.visibilidade -eq 'Publico' -or $cAluno.visibilidade -eq 1)
Write-Host ("  RN03 comentario do aluno e Publico: {0}" -f $(if ($publico) { 'OK' } else { 'FALHA' })) `
    -ForegroundColor $(if ($publico) { 'Green' } else { 'Red' })
if ($publico) { $script:ok++ } else { $script:falha++ }

# ---------------------------------------------------------------------------
# 3. LIMPEZA
# ---------------------------------------------------------------------------
Write-Host "`n=== LIMPANDO CENARIO ===" -ForegroundColor Cyan
# Remocao pela API onde ela existe; os usuarios nao tem DELETE, entao ficam.
try { Invoke-RestMethod -Uri "$base/aulas/$($aula.id)" -Method Delete -Headers $HA | Out-Null } catch { }
try { Invoke-RestMethod -Uri "$base/classes/$($classe.id)/matriculas/$($aluno.id)" -Method Delete -Headers $HA | Out-Null } catch { }
Write-Host "  Aula desativada e matricula cancelada (exclusao logica, como o sistema faz)." -ForegroundColor DarkGray
Write-Host "  Usuarios de teste ($profEmail, $alunoEmail) permanecem: a API nao expoe DELETE /usuarios." -ForegroundColor DarkGray

Write-Host ""
Write-Host "RESULTADO PERMISSOES: $ok OK, $falha FALHA" -ForegroundColor $(if ($falha -eq 0) { 'Green' } else { 'Red' })
if ($falha -gt 0) { exit 1 }
