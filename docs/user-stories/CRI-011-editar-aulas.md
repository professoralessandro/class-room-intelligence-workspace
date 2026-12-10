# Hist&#243;ria de Usu&#225;rio &#8212; Editar aulas (professor e ADMIN)
**Produto:** Class Room Intelligence
**&#201;pico:** Ensino &#8212; Conte&#250;do da aula
**ID:** `CRI-011`
**Sprint sugerido:** 1 sprint
**Prioridade:** Alta (MoSCoW: Must)
**Estimativa:** 3 pontos (UI de edi&#231;&#227;o + corre&#231;&#227;o de concorr&#234;ncia + testes + E2E)
**Depende de:** `CRI-001` (aulas) &#183; `CRI-004` (equipe do curso) &#183; `CRI-005` (estreia) &#183; `CRI-009` (materiais/v&#237;deo)

---

## 1. Contexto

O backend **j&#225; tinha** `PUT /api/aulas/{id}` com as checagens de permiss&#227;o (`GarantirGestor` +
escopo da classe), mas **a tela n&#227;o oferecia** edi&#231;&#227;o: publicada a aula, s&#243; restava **remover** e
criar outra. Isso obrigava a refazer materiais, professores e estreia por causa de um erro de
digita&#231;&#227;o.

Al&#233;m disso, o caminho de edi&#231;&#227;o tinha um **defeito real** que s&#243; apareceu ao testar: substituir a
cole&#231;&#227;o de materiais/professores da forma anterior quebrava o `SaveChanges` no EF Core 10
(`DbUpdateConcurrencyException`). A hist&#243;ria entrega a edi&#231;&#227;o **na tela**, **com autoridade
correta** e **funcionando de fato**.

---

## 2. Hist&#243;ria

> **Como** PROFESSOR, **quero** **editar as aulas dos cursos em que estou** (dono ou co-atuante),
> **para que** eu corrija t&#237;tulo, conte&#250;do, data, carga, estreia, materiais e professores sem
> republicar.
>
> **Como** ADMIN, **quero** **editar qualquer aula do sistema**, **para que** eu possa ajustar o
> conte&#250;do de qualquer curso, de qualquer professor.

---

## 3. Fluxo

```
AULAS -> card da aula -> [Editar]
        |
        v
formulario em MODO EDICAO (preenchido)
   turma TRAVADA (explica o porquê)
   titulo, data, carga, estreia, professores, materiais editáveis
        |
        v
PUT /api/aulas/{id}   (mesmo corpo do POST)
        |
   GarantirGestor  -> ALUNO 403
   escopo da classe -> professor de outro curso 403
   aula inexistente/inativa -> 404
        |
        v
"Aula atualizada." + lista recarregada
```

---

## 4. Regras de neg&#243;cio

| Regra | Descri&#231;&#227;o | Onde |
| --- | --- | --- |
| **RN70** | **PROFESSOR** edita as aulas das classes dos cursos em que &#233; **dono ou co-atuante**; **ADMIN** edita qualquer aula. A autoridade &#233; do servidor (`GarantirGestor` + `GarantirClasseAsync`). | `AulaService.AtualizarAsync`, `Escopo` |
| **RN71** | **ALUNO nunca edita** (mesmo matriculado na turma): 403. | `Escopo.GarantirGestor` |
| **RN72** | Professor **de outro curso** (n&#227;o co-atuante): **403**, e a aula nem aparece na lista dele. | `Escopo.ClassesVisiveis` |
| **RN73** | Aula **inexistente** ou **inativa** (removida) &#8594; **404**. | `AtualizarAsync` |
| **RN74** | A **turma n&#227;o muda** na edi&#231;&#227;o: mover de turma mudaria a matr&#237;cula e os destinat&#225;rios de quem j&#225; recebeu. O select mostra a turma atual e as outras ficam desabilitadas. Para outra turma, publica-se aula nova. | `editar()`, `aoTrocarTurma` |
| **RN75** | **Destinat&#225;rios n&#227;o s&#227;o reescritos** na edi&#231;&#227;o (regra do servi&#231;o): uma aula individual n&#227;o vira "turma inteira" por engano. | `AtualizarAsync` |
| **RN76** | Materiais e professores da aula s&#227;o **substitu&#237;dos** pelo conjunto enviado. Implementado **sem tocar nas cole&#231;&#245;es de navega&#231;&#227;o** (`Remove` no `DbSet` + `AddRange`): limpar/atribuir a cole&#231;&#227;o faz o EF descartar o `Remove` e o `DELETE` afeta 0 linhas. | `AtualizarAsync` |
| **RN77** | Na edi&#231;&#227;o a valida&#231;&#227;o continua: material com arquivo **ou** link (nunca os dois), professores da equipe do curso, estreia (imediata **ou** data). | `AtualizarAsync`, `ResolverEstreia`, `ResolverProfessoresDaAulaAsync` |
| **RN78** | A edi&#231;&#227;o &#233; **auditada** (RN09) como qualquer escrita: m&#233;todo `PUT`, recurso `Aula`, com o status real. | `AuditoriaMiddleware` |

---

## 5. Contrato de API (j&#225; existente, agora coberto)

| M&#233;todo | Rota | Corpo | Respostas |
| --- | --- | --- | --- |
| `PUT` | `/api/aulas/{id}` | `AulaRequestDto` (igual ao `POST`) | `200` AulaDto · `400` valida&#231;&#227;o · `403` sem permiss&#227;o · `404` n&#227;o encontrada |

Frontend: `ApiService.atualizarAula(id, payload)` com o tipo `AulaPayload` compartilhado com o criar.

---

## 6. Crit&#233;rios de aceite

1. **Dado** o card de uma aula, **ent&#227;o** existe o bot&#227;o **Editar** (professor/ADMIN) ao lado de Remover.
2. **Dado** o clique em Editar, **ent&#227;o** o formul&#225;rio abre como **"Editar aula"**, **preenchido** (t&#237;tulo, conte&#250;do,
   data, carga, estreia, materiais, professores) e o bot&#227;o &#233; **"Salvar altera&#231;&#245;es"**.
3. **Dado** a edi&#231;&#227;o, **ent&#227;o** a **turma fica travada** com a explica&#231;&#227;o.
4. **Dado** salvar, **ent&#227;o** o card reflete o novo t&#237;tulo, aparece **"Aula atualizada."** e a turma/materiais
   continuam os mesmos.
5. **Dado** um professor **de outro curso**, **ent&#227;o** `PUT` &#8594; **403** e a aula n&#227;o aparece na lista dele.
6. **Dado** um **ALUNO**, **ent&#227;o** `PUT` &#8594; **403**.
7. **Dado** o **ADMIN**, **ent&#227;o** `PUT` na aula de qualquer professor &#8594; **200**.
8. **Dado** uma aula **removida**, **ent&#227;o** `PUT` &#8594; **404**.

---

## 7. Arquivos

| Camada | Arquivos |
| --- | --- |
| Backend | `Infrastructure/Services/AulaService.cs` (`AtualizarAsync`: substitui&#231;&#227;o segura de materiais/professores) |
| Frontend | `core/api.service.ts` (`AulaPayload`, `atualizarAula`), `pages/aulas/aulas.component.ts` (bot&#227;o Editar, `editar()`, modo edi&#231;&#227;o do drawer, turma travada) |
| Testes | `class-room-Intelligence.Tests/AulaEdicaoTests.cs` (8 casos) |
| E2E | `scripts/frontend/qa-cri011-editar-aula.mjs` |

---

## 8. Testes e evid&#234;ncia

| Verifica&#231;&#227;o | Resultado |
| --- | --- |
| `dotnet test` | **130/130** (8 novos em `AulaEdicaoTests`) |
| `tsc --noEmit` | OK |
| E2E (Chromium) | edi&#231;&#227;o pela tela OK; professor B **403**; admin **200** |

Sa&#237;da do E2E (trecho):

```
formulario: { tituloDrawer: "Editar aula", tituloPreenchido: "Aula original",
              turmaDesabilitada: true, materiaisCarregados: 1, botao: "Salvar alteracoes" }
aposEdicao: { aviso: "Aula atualizada.", cardEditado: 1, cardOriginal: 0 }
apiProfessor: { titulo: "Aula editada pelo professor", materiais: 1 }   // turma preservada
profB:  { aulasVisiveis: 0, statusEdicaoDaAulaAlheia: 403 }
admin:  { status: 200, titulo: "Aula ajustada pelo ADMIN" }
console errors: 1 (HTTP 403) -- o 403 ESPERADO do teste de invasao
```

### Defeitos encontrados e corrigidos no caminho
- **`DbUpdateConcurrencyException` ao editar** (bug de produ&#231;&#227;o): `RemoveRange(cole&#231;&#227;o)` +
  **substituir** a cole&#231;&#227;o fazia o EF descartar o `Remove`; o `DELETE` afetava 0 linhas e o
  `SaveChanges` falhava. Corrigido removendo pelo `DbSet` e inserindo as novas com `AulaId`,
  **sem tocar na cole&#231;&#227;o de navega&#231;&#227;o** (vale para materiais e professores).
- **`[attr.disabled]` no `<select>` com `formControlName`**: o Angular reabilitava o controle;
  a trava da turma passou a ser por **op&#231;&#245;es desabilitadas + guarda no `aoTrocarTurma`**, com um
  campo `turmaAnteriorEdicao` para n&#227;o bloquear a pr&#243;pria turma da aula.
- **Formul&#225;rio "Editar" vazio** (antes de finalizar): o modo edi&#231;&#227;o precisa marcar a turma
  anterior **antes** de carregar a equipe, sen&#227;o a guarda recusa a turma da aula.
