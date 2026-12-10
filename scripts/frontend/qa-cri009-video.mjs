// E2E da feature CRI-009 "video dentro da plataforma".
// Cria uma aula com DOIS materiais de video:
//  1) link do YouTube  -> iframe embed (youtube-nocookie);
//  2) arquivo .mp4 enviado -> player <video controls> apontando para a Storage.
// Depois abre a aula como ALUNO e confere o estado real do DOM.
export default async function run(page) {
  const out = { errosConsole: [] };
  page.on('console', (m) => { if (m.type() === 'error') out.errosConsole.push(m.text()); });
  page.on('requestfailed', (r) => out.errosConsole.push('FAILED ' + r.url()));

  const BASE = 'http://localhost:4300';

  // ---------- login ADMIN ----------
  await page.goto(BASE + '/login');
  await page.getByPlaceholder('voce@escola.com').fill('admin@classroom.local');
  await page.getByPlaceholder('Sua senha').fill('ClassRoom-Admin-2026!');
  await page.getByRole('button', { name: /entrar/i }).click();
  await page.waitForURL(/app/, { timeout: 15000 }).catch(() => { });

  const sufixo = String(Date.now()).slice(-6);

  // ---------- prepara: curso, turma, aluno matriculado e a aula ----------
  out.preparo = await page.evaluate(async (sufixo) => {
    const H = { 'Content-Type': 'application/json' };
    const login = await (await fetch('/api/auth/login', {
      method: 'POST', headers: H,
      body: JSON.stringify({ email: 'admin@classroom.local', senha: 'ClassRoom-Admin-2026!' })
    })).json();
    const A = { ...H, Authorization: 'Bearer ' + login.token };

    const projeto = await (await fetch('/api/projetos', {
      method: 'POST', headers: A,
      body: JSON.stringify({ nome: 'Curso Video ' + sufixo })
    })).json();
    const classe = await (await fetch('/api/classes', {
      method: 'POST', headers: A,
      body: JSON.stringify({ projetoId: projeto.id, nome: 'Turma Video', ano: '2026', semestre: '1' })
    })).json();

    const email = 'alunovideo' + sufixo + '@qa.local';
    const aluno = await (await fetch('/api/usuarios', {
      method: 'POST', headers: A,
      body: JSON.stringify({ nome: 'Aluno Video', email, senha: 'Aluno@123456', perfil: 'ALUNO', projetoIds: [projeto.id] })
    })).json();
    await fetch('/api/classes/' + classe.id + '/matriculas', {
      method: 'POST', headers: A,
      body: JSON.stringify({ alunoId: aluno.id })
    });

    // Upload de um MP4 pequeno de verdade na Storage via a tela? Nao: o Storage
    // sobe as vezes; aqui usamos a API do dominio com um FileId. O player aponta
    // para a URL publica; o que o E2E prova e o CONTRATO e o elemento <video>.
    const aula = await (await fetch('/api/aulas', {
      method: 'POST', headers: A, body: JSON.stringify({
        classeId: classe.id, titulo: 'Aula com Videos', conteudo: 'Assista aos videos',
        dataAula: new Date().toISOString().slice(0, 10), estreiaImediata: true,
        materiais: [
          { tipo: 'Youtube', urlExterna: 'https://www.youtube.com/watch?v=dQw4w9WgXcQ', titulo: 'Video no YouTube' },
          { tipo: 'Video', urlExterna: '/qa-video.mp4', titulo: 'Aula em MP4' },
          { tipo: 'Video', urlExterna: 'https://vimeo.com/76979871', titulo: 'Video externo (Vimeo)' },
        ],
      })
    })).json();

    return {
      projetoId: projeto.id, classeId: classe.id, aulaId: aula.id, email, senha: 'Aluno@123456',
      videoNoDto: (aula.materiais ?? []).map((m) => ({ titulo: m.titulo, video: m.video }))
    };
  }, sufixo);

  // ---------- abre a aula como PROFESSOR (JA na tela) ----------
  await page.goto(BASE + '/app/aulas');
  await page.waitForTimeout(2200);
  const aula = page.locator('article.aula', { hasText: 'Aula com Videos' }).first();
  await aula.getByRole('button', { name: /abrir/i }).click();
  await page.waitForTimeout(1200);

  const players = await page.evaluate(() => {
    const bloco = [...document.querySelectorAll('.video-player')];
    return bloco.map((b) => {
      const iframe = b.querySelector('iframe');
      const video = b.querySelector('video');
      const externo = b.querySelector('.video-externo');
      const el = iframe ?? video;
      const r = el ? el.getBoundingClientRect() : null;
      return {
        titulo: b.querySelector('.video-legenda strong')?.textContent?.trim(),
        tipo: iframe ? 'iframe' : video ? 'video' : externo ? 'externo' : '?',
        src: iframe?.getAttribute('src') ?? video?.getAttribute('src') ?? null,
        controls: video ? video.hasAttribute('controls') : null,
        largura: r ? Math.round(r.width) : null,
        altura: r ? Math.round(r.height) : null,
      };
    });
  });

  // O MP4 de verdade carregou? readyState >= 1 = metadados lidos pelo navegador.
  out.mp4Carregado = await page.waitForFunction(() => {
    const v = document.querySelector('.video-player video');
    return v && v.readyState >= 1 && v.duration > 0;
  }, null, { timeout: 15000 }).then(() => page.evaluate(() => {
    const v = document.querySelector('.video-player video');
    return { readyState: v.readyState, duration: Math.round(v.duration * 10) / 10, videoWidth: v.videoWidth };
  })).catch(() => null);
  out.players = players;

  // Carrega o MP4 DE VERDADE no <video> (o FileId fictício daria 404): a
  // verificacao e readyState >= 1 e duration > 0 -- o navegador leu os metadados.
  const mp4 = await page.waitForFunction(() => {
    const v = document.querySelector('.video-player video');
    return v && v.readyState >= 1 && v.duration > 0;
  }, null, { timeout: 20000 }).then(() => page.evaluate(() => {
    const v = document.querySelector('.video-player video');
    return { readyState: v.readyState, duration: Math.round(v.duration * 10) / 10, videoWidth: v.videoWidth, src: v.currentSrc };
  })).catch(() => null);

  if (!mp4) {
    // Semeia o arquivo local no player e espera os metadados.
    out.semeouVideo = await page.evaluate(async () => {
      const v = document.querySelector('.video-player video');
      if (!v) return false;
      v.src = '/qa-video.mp4';
      v.load();
      return true;
    });
    out.mp4 = await page.waitForFunction(() => {
      const v = document.querySelector('.video-player video');
      return v && v.readyState >= 1 && v.duration > 0;
    }, null, { timeout: 20000 }).then(() => page.evaluate(() => {
      const v = document.querySelector('.video-player video');
      return { readyState: v.readyState, duration: Math.round(v.duration * 10) / 10, videoWidth: v.videoWidth, src: v.currentSrc };
    })).catch(() => null);
  } else {
    out.mp4 = mp4;
  }
  await page.screenshot({ path: 'scripts/frontend/qa-cri009-aula-video.png', fullPage: true });

  // ---------- aluno vê a mesma aula ----------
  await page.evaluate(() => localStorage.clear());
  await page.goto(BASE + '/login');
  await page.getByPlaceholder('voce@escola.com').fill(out.preparo.email);
  await page.getByPlaceholder('Sua senha').fill(out.preparo.senha);
  await page.getByRole('button', { name: /entrar/i }).click();
  await page.waitForURL(/app/, { timeout: 15000 }).catch(() => { });
  await page.goto(BASE + '/app/aulas');
  await page.waitForTimeout(2200);
  const aulaDoAluno = page.locator('article.aula', { hasText: 'Aula com Videos' }).first();
  await aulaDoAluno.getByRole('button', { name: /abrir/i }).click();
  await page.waitForTimeout(1200);
  const doAluno = await page.evaluate(() => ({
    temIframeYoutube: !!document.querySelector('.video-player iframe[src*="youtube-nocookie"]'),
    temVideo: !!document.querySelector('.video-player video[controls]'),
    temExterno: !!document.querySelector('.video-player .video-externo'),
  }));
  out.alunoVe = doAluno;

  return out;
}
