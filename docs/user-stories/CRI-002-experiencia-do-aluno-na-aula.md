# História de Usuário — Experiência do aluno na aula (preview, download, conclusão e 5 estrelas)

**Produto:** Class Room Intelligence
**Épico:** Ensino — Consumo da aula pelo aluno
**ID sugerido:** `CRI-002`
**Sprint sugerido:** 1 sprint
**Prioridade:** Alta (MoSCoW: Must)
**Estimativa:** 8 pontos (backend + frontend + testes + validação)
**Depende de:** `CRI-001` (aulas, materiais, Storage API) · `StorageFilesService` (RN07)

---

## 1. Contexto

Em `CRI-001` o aluno já enxergava a aula e os materiais, mas em **formato de lista**: um
ícone, um título e um botão "Abrir link/arquivo". Três lacunas ficaram claras:

1. **Sem preview** — vídeo do YouTube e imagem apareciam só como texto; o aluno precisava
   abrir outra aba para saber o que era.
2. **Sem download** — material enviado (PDF/imagem) só abria; não havia como guardar.
3. **Sem "terminei e avaliar"** — nenhuma forma de o aluno marcar a aula como concluída e
   dar feedback (nota), e nenhum rating agregado para o professor enxergar.

Além disso, o comentário do aluno ainda podia, num caminho de borda, aparecer com
`Privado`. Esta história fecha isso: **comentário de aluno é sempre público**.

---

## 2. Histórias

> **Como** **ALUNO**, **quero** ver previews (YouTube/imagem/PDF) e conseguir baixar o
> material, **para que** eu entenda o conteúdo antes de abrir e possa guardar o arquivo.

> **Como** **ALUNO**, **quero** marcar a aula como **concluída** e, só depois disso, dar
> de **1 a 5 estrelas**, **para que** eu registre meu avanço e dê feedback da aula.

> **Como** **PROFESSOR/ADMIN**, **quero** ver a **média das notas** da aula,
> **para que** eu saiba como a turma avaliou o conteúdo.

> **Como** **ALUNO**, **quero** que meus comentários sejam **sempre públicos** (e saber
> disso), **para que** eu entenda que a turma e o professor leem o que escrevo.

---

## 3. Fluxo completo (workflow)

```
┌───────────────────────┐   ┌──────────────────────────────┐   ┌──────────────────────────┐
│ 1. ALUNO abre a aula  │──►│ 2. Vê PREVIEW (YouTube/img)  │──►│ 3. Baixa o material      │
│ /app/aulas            │   │    e PDF embutido            │   │ (Abrir / Baixar)         │
└───────────────────────┘   └──────────────────────────────┘   └────────────┬─────────────┘
                                                                            ▼
┌──────────────────────────┐   ┌──────────────────────────────┐   ┌──────────────────────────┐
│ 6. PROFESSOR vê a MÉDIA  │◄──│ 5. ALUNO dá 1..5 ESTRELAS    │◄──│ 4. ALUNO marca CONCLUÍDA │
│ (★★★★☆ 4.5 · 12 votos)   │   │ (só habilitado após concluir)│   │ (botão "Marcar concluída")│
└──────────────────────────┘   └──────────────────────────────┘   └──────────────────────────┘
```

**Ordem obrigatória** (RN11): não dá para votar sem concluir. O servidor recusa com
`409` ("Marque a aula como concluida antes de avalia-la."). O botão de estrelas só
aparece depois da conclusão.

---

## 4. Regras de negócio (RN)

| Regra    | Descrição                                                                                          | Onde |
| -------- | -------------------------------------------------------------------------------------------------- | ---- |
| **RN11** | O aluno marca a aula como **concluída**; **só depois** pode avaliar com **1..5 estrelas**          | `AulaProgressoService` |
| **RN12** | Progresso é **por aluno e por aula** (uma linha por `AulaId`+`AlunoId`); reavaliar **sobrescreve** a nota | índice único `IX_AulaProgressos_AulaId_AlunoId` |
| **RN13** | Só o **ALUNO destinatário** da aula conclui/avalia (matriculado + aula para ele); professor/ADMIN não | `GarantirAulaDoAlunoAsync` |
| **RN14** | Nota fora de `1..5` → `400`; avaliar antes de concluir → `409`                                       | validação no serviço |
| **RN15** | A **média das notas** é pública a quem vê a aula (`MediaNotas`/`QuantidadeAvaliacoes`)              | `AulaService.Projetar` |
| **RN03'** | Comentário de **ALUNO é sempre público** — servidor força `Publico`, ignorando o corpo             | `ComentarioService` |

---

## 5. Contrato de API (novas rotas)

| Método | Rota                         | Perfil | Resposta |
| ------ | ---------------------------- | ------ | -------- |
| `GET`  | `/api/aulas/{id:guid}/progresso` | ALUNO  | `ProgressoAulaDto` |
| `POST` | `/api/aulas/{id:guid}/concluir`  | ALUNO  | `ProgressoAulaDto` (concluída) |
| `PUT`  | `/api/aulas/{id:guid}/avaliar`   | ALUNO  | `ProgressoAulaDto` (nota 1..5) |

`AulaDto` ganhou `Progresso` (nulo para professor/ADMIN), `MediaNotas` e
`QuantidadeAvaliacoes`. Erros: `400` (nota inválida), `403` (não é aluno da aula),
`409` (avaliar sem concluir).

---

## 6. Critérios de aceite

1. **Dado** uma aula com material do YouTube, **quando** o aluno abre, **então** vê a
   thumbnail do vídeo com play (preview), além do link.
2. **Dado** um material de imagem, **quando** aberto, **então** aparece a miniatura e as
   ações **Abrir** e **Baixar**.
3. **Dado** um material PDF, **então** existe pré-visualização embutida (iframe).
4. **Dado** um aluno numa aula ainda não concluída, **então** não há estrelas; há o botão
   "Marcar aula como concluída".
5. **Dado** que o aluno conclui, **então** aparecem 5 estrelas e o selo "Aula concluída".
6. **Dado** um aluno, **quando** tenta `PUT /avaliar` antes de concluir, **então** `409`.
7. **Dado** uma nota 0 ou 6, **então** `400`.
8. **Dado** que o aluno vota 5, **então** a média pública vira `5.0 · 1 avaliação` e
   reavaliar troca a nota (sem duplicar linha).
9. **Dado** um professor/ADMIN, **quando** abre a aula, **então** vê a média, mas **não**
   tem progresso próprio nem consegue concluir/avaliar (`403`).
10. **Dado** um aluno, **quando** envia comentário com `visibilidade=Privado`, **então**
    o comentário é gravado como `Publico` (nunca privado).
11. **Dado** um aluno, **então** nenhum comentário `Privado` aparece na listagem dele.

---

## 7. Arquivos (o que a entrega tocou)

| Camada         | Arquivos |
| -------------- | -------- |
| Domain         | `Entities/ClassRoom/Aula.cs` (`AulaProgresso`) |
| Application    | `Dtos/Dtos.cs` (`ProgressoAulaDto`, `AvaliarAulaRequestDto`, campos de rating), `Interfaces/IServices.cs` (`IAulaProgressoService`) |
| Infrastructure | `Persistence/ClassRoomDbContext.cs`, `Persistence/Migrations/*_AulaProgresso.cs`, `Services/AulaProgressoService.cs`, `Services/AulaService.cs`, `Services/ComentarioAlunoServices.cs` |
| API            | `Controllers/DomainControllers.cs` (rotas de progresso), `Program.cs` (DI) |
| Frontend       | `pages/aulas/aulas.component.ts` (previews, download, conclusão, estrelas), `core/models.ts`, `core/api.service.ts` |
| Testes         | `class-room-Intelligence.Tests/AulaProgressoTests.cs` (8 casos) + ajuste em `AulaServiceTests.cs` |
| Docs           | `docs/user-stories/CRI-002-experiencia-do-aluno-na-aula.md` (este arquivo) |

---

## 8. Testes e evidência de validação

| Verificação | Resultado |
| ----------- | --------- |
| `dotnet build` (API + testes) | 0 erros |
| `dotnet test` (SQL Server real, migrations) | **40/40** |
| E2E API (concluir → avaliar → média; 409 antes de concluir; 400 nota fora do range; comentário público) | ✅ |
| Navegador (Chromium headless, ALUNO) | 0 erros de console, 0 requisições falhas; preview YouTube + imagem, **Baixar**, **Aula concluída**, **5 estrelas acesas**, rating **★★★★★ 5.0 · 1 avaliação** |

---

## 9. Definição de pronto

- [x] Preview de YouTube (thumbnail), imagem (miniatura) e PDF (iframe).
- [x] Download do material (Abrir / Baixar).
- [x] Conclusão da aula + avaliação 1..5 estrelas, com a ordem concluir→avaliar aplicada.
- [x] Média das notas visível na aula.
- [x] Comentário de aluno sempre público (render + servidor).
- [x] Testes unitários (8) e E2E; validação no navegador com screenshot.
- [x] Migration versionada (`AulaProgresso`).

---

## 10. Fora de escopo (próximas histórias)

- Ranking/estatística por turma ou por aluno (nota média, taxa de conclusão).
- Comentário/resposta do professor em thread.
- Download em lote (zip) de todos os materiais da aula.
