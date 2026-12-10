SET NOCOUNT ON;
SELECT COUNT(*) AS Total FROM ESCOLA.LembretesAulaEnviados;
SELECT TOP 5 Email, CONVERT(VARCHAR(19), EnviadoEm, 120) AS EnviadoEm
FROM ESCOLA.LembretesAulaEnviados ORDER BY EnviadoEm DESC;
