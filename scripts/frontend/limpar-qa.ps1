# Limpa os dados de QA (cursos/aulas/professores criados pela automacao) sem
# tocar no ADMIN e nos dados de catalogo cadastrados a mao.
# SQL direto no container do SQL Server (mesmas credenciais da API).
param([switch]$Executar)

$envFile = Get-Content (Join-Path $PSScriptRoot '..\..\.env') -Raw
$senha = ([regex]::Match($envFile, 'MSSQL_SA_PASSWORD=(.+?)(\r?\n|$)')).Groups[1].Value.Trim()

$sql = @'
SET NOCOUNT ON;
DELETE FROM ESCOLA.AulaProfessores;
DELETE FROM ESCOLA.AulaAlunos;
DELETE FROM ESCOLA.AulaMateriais;
DELETE FROM ESCOLA.AulaComentarios;
DELETE FROM ESCOLA.AulaProgressos;
DELETE FROM ESCOLA.Aulas;
DELETE FROM ESCOLA.Matriculas;
DELETE FROM ESCOLA.Classes;
DELETE FROM ESCOLA.AlunoComentarios;
DELETE FROM ESCOLA.ProjetoProfessores;
DELETE FROM ESCOLA.AlunoProjetos;
DELETE FROM ESCOLA.Projetos;
DELETE FROM USUARIO.LogAuditoria;
DELETE FROM USUARIO.Usuarios WHERE Perfil <> 'ADMIN';
SELECT 'restante: cursos=' + CAST((SELECT COUNT(*) FROM ESCOLA.Projetos) AS VARCHAR) +
       ' aulas=' + CAST((SELECT COUNT(*) FROM ESCOLA.Aulas) AS VARCHAR) +
       ' professores=' + CAST((SELECT COUNT(*) FROM USUARIO.Usuarios WHERE Perfil='PROFESSOR') AS VARCHAR) +
       ' alunos=' + CAST((SELECT COUNT(*) FROM USUARIO.Usuarios WHERE Perfil='ALUNO') AS VARCHAR);
'@

if (-not $Executar) { Write-Output $sql; return }

$sql | docker exec -i class-room-intelligence-sqlserver-1 /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $senha -C -d ClassRoomIntelligence -b
