# Hist&#243;ria de Usu&#225;rio &#8212; V&#237;deo dentro da plataforma
**Produto:** Class Room Intelligence
**&#201;pico:** Ensino &#8212; Conte&#250;do da aula
**ID:** `CRI-009`
**Sprint sugerido:** 1 sprint
**Prioridade:** Alta (MoSCoW: Should)
**Estimativa:** 3 pontos (regra no dom&#237;nio + player + upload + testes + E2E)
**Depende de:** `CRI-001` (materiais da aula) &#183; `CRI-005` (estreia) &#183; Storage API (RN07)

---

## 1. Contexto

A aula j&#225; aceita material do tipo **YouTube** (link) e **V&#237;deo** (arquivo enviado para a Storage),
mas na tela os dois apareciam como **miniatura** com bot&#227;o &#8220;Abrir link&#8221; / &#8220;Abrir&#8221;: o aluno sa&#237;a da
plataforma para assistir. Um v&#237;deo &#233; o conte&#250;do principal de uma videoaula &#8212; ele precisa ser
**assistido ali**, em escala grande, como numa plataforma de curso (Alura/Hotmart).

A hist&#243;ria transforma os materiais de v&#237;deo em **player embutido**: YouTube vira `iframe`, arquivo
enviado (MP4) vira `<video controls>`, e um link de site que n&#227;o aceita embed cai para um bot&#227;o
&#8220;Assistir em nova aba&#8221;.

---

## 2. Hist&#243;ria

> **Como** aluno, **quero** que qualquer **v&#237;deo** da aula (link do YouTube **ou** arquivo MP4 enviado)
> seja exibido num **player em escala grande dentro da plataforma**, **para que** eu assista &#224; aula
> sem sair do sistema nem abrir outra aba.

---

## 3. Fluxo

```
PROFESSOR cadastra material
   |  tipo Youtube + link ............  domínio: extrai id  ->  Fonte=Youtube
   |  tipo Video  + arquivo (Storage) .  domínio: FileId    ->  Fonte=Arquivo
   |  tipo Video  + link .mp4 .........  domínio: extensão  ->  Fonte=Arquivo
   |  tipo Video  + link de outro site   domínio: sem embed ->  Fonte=Link
   v
AulaService.PreencherVideosAsync  (lê Tipo/FileId/Url do BANCO, aplica MaterialVideoResolver)
   v
MaterialDto.Video { fonte, videoYoutubeId?, url? }  ->  JSON
   v
AULAS (Angular) escolhe o player pela `fonte`:
   Youtube  -> <iframe youtube-nocookie 16:9>      (SafeResourceUrl)
   Arquivo  -> <video controls preload=metadata>   (URL da Storage ou link direto)
   Link     -> aviso + botão "Assistir em nova aba"
   Desconhecido -> aviso "edite a aula para anexar o vídeo"
```

---

## 4. Regras de neg&#243;cio

| Regra | Descri&#231;&#227;o | Onde |
| --- | --- | --- |
| **RN50** | A **decis&#227;o de reprodu&#231;&#227;o** mora no **dom&#237;nio** (`MaterialVideoResolver`) e viaja pronta no `MaterialDto.Video`; o front **n&#227;o repete** o regex do YouTube &#8212; s&#243; escolhe o player. | `Aula.cs` (Domain), `Dtos.cs`, `AulaService` |
| **RN51** | Preced&#234;ncia: **YouTube** &gt; **arquivo** &gt; **link direto de arquivo** &gt; **link externo**. Um link do YouTube colado como &#8220;V&#237;deo&#8221; tamb&#233;m toca embutido; o arquivo (nosso) ganha de link quando os dois existem. | `MaterialVideoResolver.Resolver` |
| **RN52** | Link direto de **arquivo de v&#237;deo** (`.mp4/.m4v/.webm/.ogv/.ogg/.mov`, com ou sem query string) &#233; **player de arquivo**, n&#227;o p&#225;gina externa. | `MaterialVideoResolver.EhArquivoDeVideo` |
| **RN53** | O YouTube usa **`youtube-nocookie.com/embed`** (sem cookies de rastreio antes do play) com `rel=0&modestbranding=1`. O `iframe.src` passa por `bypassSecurityTrustResourceUrl` (URL montada por n&#243;s a partir de id de 11 caracteres) &#8212; sem isso o Angular sanitiza e o iframe fica em branco. | `aulas.component.ts` |
| **RN54** | O **arquivo** usa `<video controls preload="metadata" playsinline>` com a URL p&#250;blica da Storage (`storage.publicFileUrl(FileId)`), o mesmo caminho da foto e do PDF &#8212; a API n&#227;o precisa conhecer a URL do ambiente. | `aulas.component.ts` |
| **RN55** | O player ocupa **largura total** da aula em **16:9** (`aspect-ratio`), fundo preto, com o t&#237;tulo e o tipo embaixo. No escuro, o v&#237;deo n&#227;o &#8220;brilha&#8221; (moldura escura). | `aulas.component.ts` (styles) |
| **RN56** | **Upload de v&#237;deo tem limite pr&#243;prio: 24 MB** (imagem/PDF seguem 5 MB). O base64 cresce ~33%, ent&#227;o o nginx sobe para **36m**. Acima do limite, a orienta&#231;&#227;o &#233; usar link do YouTube. | `aulas.component.ts`, `docker/nginx.conf` |
| **RN57** | O JSON usa **`videoYoutubeId`** (n&#227;o `YouTubeId`): o camelCase do ASP.NET transformaria `YouTubeId` em `youTubeId` (Y no meio do PascalCase), e o front recebia `null` &#8212; defeito pego no E2E. | `VideoReproducaoDto` |
| **RN58** | Material que **n&#227;o &#233; v&#237;deo** n&#227;o recebe `Video` (`null`); v&#237;deo sem arquivo e sem link vira `Desconhecido` e a tela orienta a editar. | `MaterialVideoResolver` |

---

## 5. Contrato de API

| M&#233;todo | Rota | Novidade |
| --- | --- | --- |
| `GET` | `/api/aulas[/{id}]` | `materiais[].video`: `{ fonte: "Youtube"\\|"Arquivo"\\|"Link"\\|"Desconhecido", videoYoutubeId?, url? }` |

`VideoReproducaoDto` &#233; **derivado** (n&#227;o persistido): `ArquivoFileId`, `UrlExterna` e `Tipo` continuam
sendo a fonte da verdade. Nenhuma migra&#231;&#227;o nova.

---

## 6. Crit&#233;rios de aceite

1. **Dado** material `Youtube` com link `youtu.be/...`, **ent&#227;o** `fonte=Youtube` e um `<iframe>` 16:9
   apontando para `youtube-nocookie.com/embed/<id>`.
2. **Dado** material `Video` com `FileId` da Storage, **ent&#227;o** `fonte=Arquivo` e `<video controls>`
   tocando a URL p&#250;blica.
3. **Dado** material `Video` com link direto `.mp4`, **ent&#227;o** `fonte=Arquivo` (player), **n&#227;o** link externo.
4. **Dado** material `Video` com link de site que n&#227;o &#233; arquivo (ex.: Vimeo), **ent&#227;o** `fonte=Link`
   com bot&#227;o &#8220;Assistir em nova aba&#8221;.
5. **Dado** material que n&#227;o &#233; v&#237;deo, **ent&#227;o** `video = null` e a tela n&#227;o muda.
6. **Dado** o aluno, **ent&#227;o** ele v&#234; os mesmos players do professor (sem sair da plataforma).
7. **Dado** o player, **ent&#227;o** ele ocupa a largura da aula e mant&#233;m 16:9.

---

## 7. Arquivos

| Camada | Arquivos |
| --- | --- |
| Domain | `Entities/ClassRoom/Aula.cs` (`MaterialVideo`, `VideoFonte`, `MaterialVideoResolver`, `EhArquivoDeVideo`) |
| Application | `Dtos/Dtos.cs` (`MaterialDto.Video`, `VideoReproducaoDto`) |
| Infrastructure | `Services/AulaService.cs` (`PreencherVideosAsync` lendo do banco; proje&#231;&#227;o sem `[NotMapped]`) |
| Frontend | `core/models.ts` (`VideoReproducao`, `VideoFonte`), `pages/aulas/aulas.component.ts` (player, `youtubeEmbed` com sanitizer, estilos, limite de upload) |
| Infra | `docker/nginx.conf` (`client_max_body_size 36m`) |
| Testes | `class-room-Intelligence.Tests/MaterialVideoTests.cs` (15 casos) |
| E2E | `scripts/frontend/qa-cri009-video.mjs` |

---

## 8. Testes e evid&#234;ncia

| Verifica&#231;&#227;o | Resultado |
| --- | --- |
| `dotnet test` | **112/112** (15 novos de v&#237;deo) |
| `tsc --noEmit` | OK |
| E2E (Chromium) | YouTube = iframe; MP4 = `<video controls>` com **`readyState 4`, `duration 10s`, `videoWidth 640`**; Vimeo = fallback; aluno v&#234; os tr&#234;s |

Sa&#237;da do E2E (trecho):

```
players: [
 { titulo: "Video no YouTube", tipo: "iframe", src: ".../youtube-nocookie.com/embed/dQw4w9WgXcQ?rel=0...", 942x490 },
 { titulo: "Aula em MP4",     tipo: "video",  src: "/qa-video.mp4", controls: true, 942x530 },
 { titulo: "Video externo (Vimeo)", tipo: "externo" }
]
mp4Carregado: { readyState: 4, duration: 10, videoWidth: 640 }
alunoVe: { temIframeYoutube: true, temVideo: true, temExterno: true }
```

### Defeitos encontrados e corrigidos no caminho
- **Iframe em branco**: o Angular sanitiza `iframe.src`; a URL do YouTube foi trocada por
  `SafeResourceUrl` (cache por id) &#8212; sem isso o v&#237;deo nunca carregava.
- **`youTubeId` vs `youtubeId`**: o camelCase derrubou o Y inicial; o campo passou a ser
  `VideoYoutubeId` &#8594; `videoYoutubeId` no JSON.
- **Decis&#227;o lendo o DTO**: `PreencherVideos` consultava `MaterialDto` (que n&#227;o traz a `[NotMapped]`),
  ent&#227;o nunca decidia; passou a ler `Tipo/FileId/Url` **do banco**.
- **MP4 como &#8220;p&#225;gina externa&#8221;**: um link direto `.mp4` ca&#237;a no bot&#227;o &#8220;Abrir em nova aba&#8221;; agora
  vira player (`EhArquivoDeVideo`).
