# Hist&#243;ria de Usu&#225;rio &#8212; Lembrete de aula por e-mail

**Produto:** Class Room Intelligence
**&#201;pico:** Ensino &#8212; Comunica&#231;&#227;o
**ID:** `CRI-007`
**Sprint sugerido:** 1 sprint
**Prioridade:** M&#233;dia-alta (MoSCoW: Should)
**Estimativa:** 3 pontos (job + e-mail + migra&#231;&#227;o + testes)
**Depende de:** `CRI-005` (data da aula e estreia) &#183; `CRI-006` (destinat&#225;rios / link at&#233; a aula)
**Refer&#234;ncia de implementa&#231;&#227;o:** `chatbot-conversacional-agent-backend` (Hangfire + `IEmailSender`/SMTP + job recorrente com timezone)

---

## 1. Contexto

A aula tem data e o aluno pode at&#233; n&#227;o abrir a plataforma no dia. O WhatsApp (RN08) existe, mas
n&#227;o tem um motor de agendamento com hist&#243;rico e retry. O projeto de refer&#234;ncia
(chatbot-conversacional) j&#225; resolvia esse tipo de &#8220;aviso programado&#8221; com **Hangfire** (storage no
mesmo SQL Server) + um contrato de e-mail (`IEmailSender`, SMTP real e um `LogEmailSender` para dev).

Esta hist&#243;ria porta essa estrutura para o Class Room: **todo dia, avisar os alunos de cada aula
que acontece amanh&#227;**, por e-mail, sem duplicar o aviso.

---

## 2. Hist&#243;ria

> **Como** ALUNO, **quero** receber um **e-mail um dia antes** da aula (t&#237;tulo, data, curso, turma,
> professor e um link para a aula), **para que** eu me organize e n&#227;o perca a aula.
>
> **Como** ADMIN, **quero** o envio como um **job recorrente** com hist&#243;rico e retry, **para que** um
> SMTP fora do ar n&#227;o perca o aviso nem derrube a API.

---

## 3. Fluxo

```
                  09:00 (America/Sao_Paulo), todo dia
Hangfire Recorrente  "lembrete-aulas-amanha"
        |
        v
LembreteAulaJob.ExecutarAsync(null)
        |
        +--> aulas ATIVAS com DataAula = AMANHA e já estreadas
        |        (EstreiaImediata OU DataEstreia <= hoje)
        |
        +--> para cada aula:
        |     professores (AulaProfessores) ou, se vazio, dono do curso
        |     destinatários = matriculados na turma E (turma inteira OU destinado a ele)
        |     já avisados = ESCOLA.LembretesAulaEnviados (AulaId, AlunoId)
        |
        +--> AulaEmailService.EnviarLembreteAulaAsync" (HTML)
        |        |
        |        +-- OK  -> grava LembreteAulaEnviado (idempotência)
        |        +-- erro -> log + NÃO grava (próxima execução tenta de novo)
        |
        v
painel /hangfire: job "Succeeded", Duração, Latência e histórico
```

---

## 4. Regras de neg&#243;cio

| Regra    | Descri&#231;&#227;o                                                                                                                                                                                                                            | Onde                                          |
| -------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | --------------------------------------------- |
| **RN32** | O job roda **todo dia &#224;s 09:00 (America/Sao_Paulo)** &#8212; 09h e n&#227;o madrugada: e-mail de madrugada &#233; lido como spam.                                                                                                         | `Program.cs` (`RecurringJobOptions.TimeZone`) |
| **RN33** | Avisa **exatamente as aulas de amanh&#227;** (igualdade de data, n&#227;o janela): o aviso &#233; &#250;nico e n&#227;o se repete v&#225;rios dias.                                                                                            | `LembreteAulaJob.ExecutarAsync`               |
| **RN34** | **Quem recebe** &#233; a mesma regra de destinat&#225;rio do aluno logado: matriculado ATIVO na turma **e** (aula para a turma inteira **ou** destinat&#225;rio expl&#237;cito). Aluno ativo e com e-mail.                                     | `DestinatariosDaAula.AlunosQueRecebem`        |
| **RN35** | **Aula n&#227;o estreada n&#227;o gera aviso** (o aluno n&#227;o conseguiria abrir o link); aula inativa e de outro dia tamb&#233;m n&#227;o.                                                                                                  | `LembreteAulaJob`                             |
| **RN36** | **Idempotente em dois n&#237;veis:** (1) a tabela `LembretesAulaEnviados` impede reenvio ao mesmo aluno; (2) o **&#237;ndice &#250;nico (AulaId, AlunoId)** garante no banco mesmo com dois workers. Retry do Hangfire continua de onde parou. | `LembreteAulaEnviado`, `ClassRoomDbContext`   |
| **RN37** | **S&#243; marca enviado quando o e-mail SAIU** (ou foi simulado em dev). Falha de SMTP &#8594; n&#227;o grava &#8594; pr&#243;xima execu&#231;&#227;o tenta de novo. Uma falha de um aluno n&#227;o interrompe os outros.                      | `AulaEmailService`, `LembreteAulaJob`         |
| **RN38** | `Email:Ativo=false` (padr&#227;o) usa o **`LogEmailSender`**: o job roda inteiro e nada sai; o log avisa em WARNING. Pedir envio real sem Host/Usuario/Senha **falha no start** (fail-fast).                                                   | `Program.cs`, `LogEmailSender`                |
| **RN39** | O e-mail escapa texto livre (nome do aluno, t&#237;tulo) e usa `Email:UrlBase` no link (a mesma tela de Aulas, `?aulaId` de `CRI-006`).                                                                                                        | `AulaEmailService`                            |
| **RN40** | O painel do Hangfire fica **s&#243; em Development** e exige **HTTP Basic** (`Hangfire:Dashboard`); sem credencial, **nega** (fail-closed).                                                                                                    | `HangfireDashboardAuthFilter`, `Program.cs`   |
| **RN41** | Hangfire usa o **mesmo SQL Server** da aplica&#231;&#227;o (schema `HangFire` criado no primeiro start) &#8212; mesma escolha do projeto de refer&#234;ncia.                                                                                   | `AddHangfire`/`UseSqlServerStorage`           |

---

## 5. Estrutura (espelhando o projeto de refer&#234;ncia)

| Refer&#234;ncia (`chatbot-conversacional`)                               | Aqui (`class-room-Intelligence`)                                                                     |
| ------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------------------- |
| `IEmailSender` + `SmtpEmailSender` + `LogEmailSender`                    | `Services/EmailSender.cs` (mesmo contrato, `System.Net.Mail`)                                        |
| `Faturamento:Email` (options)                                            | `EmailOptions` (se&#231;&#227;o `Email`)                                                             |
| `TrialEmailService` (HTML + `Escapar`)                                   | `Services/AulaEmailService.cs`                                                                       |
| `TrialLembreteJob` (`[AutomaticRetry]`, &#8220;exatamente N dias&#8221;) | `Services/LembreteAulaJob.cs` (`[AutomaticRetry(Attempts=3)]`, &#8220;exatamente amanh&#227;&#8221;) |
| `AddHangfire(...).UseSqlServerStorage(...)` + `AddHangfireServer()`      | `Program.cs`                                                                                         |
| `IRecurringJobManager.AddOrUpdate<T>(id, ..., cron, TimeZone)`           | `Program.cs` (`lembrete-aulas-amanha`, `0 9 * * *`)                                                  |
| `UseHangfireDashboard` + `HangfireDashboardAuthFilter`                   | `Middleware/HangfireDashboardAuthFilter.cs`                                                          |

---

## 6. Contrato e configura&#231;&#227;o

| Item               | Valor                                                                                                                                                                                                             |
| ------------------ | ----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| Job recorrente     | `lembrete-aulas-amanha` &#8594; `LembreteAulaJob.ExecutarAsync(null)`                                                                                                                                             |
| Cron               | `0 9 * * *` (America/Sao_Paulo)                                                                                                                                                                                   |
| Painel             | `http://localhost:5109/hangfire` (Basic auth; s&#243; Development)                                                                                                                                                |
| Pacotes            | `Hangfire.Core` 1.8.17 (Infra), `Hangfire.AspNetCore`/`Hangfire.SqlServer` 1.8.17 (Api), `Newtonsoft.Json` 13.0.4 (fix NU1903)                                                                                    |
| Config             | `Email:{Ativo,Host,Porta,UsarSsl,Usuario,Senha,Remetente,RemetenteNome,UrlBase}`; `Hangfire:Dashboard:{Enabled,Path,UserName,Password}`                                                                           |
| Env (compose)      | `Email__*` via `.env`: `EMAIL_ATIVO`, `EMAIL_HOST`, `EMAIL_PORTA`, `EMAIL_SSL`, `EMAIL_USUARIO`, `EMAIL_SENHA`, `EMAIL_REMETENTE`, `EMAIL_REMETENTE_NOME`; `HANGFIRE_DASHBOARD_USUARIO`, `HANGFIRE_DASHBOARD_SENHA` |
| Migra&#231;&#227;o | `LembreteAulaEmail` &#8212; tabela `ESCOLA.LembretesAulaEnviados` (`AulaId`, `AlunoId`, `Email`, `EnviadoEm`, &#237;ndice &#250;nico `(AulaId, AlunoId)`)                                                         |

---

## 7. Crit&#233;rios de aceite

1. **Dado** uma aula de amanh&#227; (turma inteira), **ent&#227;o** o job envia **um** e-mail por aluno
   matriculado ativo, com t&#237;tulo, data, curso, turma, professore(s) e link.
2. **Dado** o job rodando **de novo**, **ent&#227;o** nenhum aluno recebe duas vezes (`0 e-mails` na segunda).
3. **Dado** uma aula de outro dia ou **inativa**, **ent&#227;o** nenhum e-mail.
4. **Dado** uma aula **individual**, **ent&#227;o** s&#243; o destinat&#225;rio marcado recebe.
5. **Dado** uma aula **n&#227;o estreada**, **ent&#227;o** nenhum e-mail (mas a aula continua existindo).
6. **Dado** SMTP fora do ar, **ent&#227;o** nada &#233; marcado como enviado e a pr&#243;xima execu&#231;&#227;o entrega.
7. **Dado** aluno sem e-mail, **ent&#227;o** o job n&#227;o quebra e segue para os outros.
8. **Dado** `Email:Ativo=false`, **ent&#227;o** o job roda e o log diz que o e-mail foi **SIMULADO**.
9. **Dado** o painel em `/hangfire`, **ent&#227;o** exige usu&#225;rio/senha e mostra o job `Succeeded` com dura&#231;&#227;o
   e lat&#234;ncia.

---

## 8. Testes e evid&#234;ncia

| Verifica&#231;&#227;o                                 | Resultado                                                                                                         |
| ----------------------------------------------------- | ----------------------------------------------------------------------------------------------------------------- |
| `dotnet test` (SQL Server real)                       | **92/92** (7 novos em `LembreteAulaEmailTests`)                                                                   |
| Build                                                 | sem warnings; **NU1903** do `Newtonsoft.Json` resolvido (fix de vers&#227;o)                                      |
| Migration                                             | `LembreteAulaEmail` s&#243; com a tabela nova                                                                     |
| Job no container                                      | log: `Job registrado: lembrete-aulas-amanha (09:00, America/Sao_Paulo)`                                           |
| Disparo real (painel `/hangfire` &#8594; Trigger now) | 1&#170; execu&#231;&#227;o: `Lembrete de aulas de 2026-12-11: 1 aula(s), 1 e-mail(s)`; 2&#170;: **`0 e-mail(s)`** |
| Banco                                                 | `ESCOLA.LembretesAulaEnviados`: **1** linha (aluno que recebeu)                                                   |
| Painel                                                | `Succeeded Jobs` com 3 execu&#231;&#245;es do `LembreteAulaJob.ExecutarAsync` (screenshot)                        |

### Defeitos encontrados e corrigidos no caminho

- **Painel 401**: o `UseHangfireDashboard` ficava **depois** do `UseAuthentication` e o esquema padr&#227;o
  (JWT) respondia 401 antes do painel. Movido para **antes**, com filtro Basic pr&#243;prio (fail-closed).
- **Filtro usava `DashboardResponse.Headers`**, que n&#227;o existe nesta vers&#227;o do Hangfire: trocado
  pelo `HttpContext` real (o desafio `WWW-Authenticate` chega ao navegador).
- **NU1903** (`Newtonsoft.Json 11.0.1` transitivo do Hangfire): fixado em 13.0.4, mesmo tratamento dado
  ao `Pkcs` (coment&#225;rio no `.csproj`).
