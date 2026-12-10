// E2E da feature CRI-006 "Professores por aula + calendario navegavel".
// Autocontido (banco limpo): cria o professor co-atuante, o curso pela UI com
// equipe + RESPONSAVEL, a aula dada SO pelo co-atuante, e verifica:
//  - detalhe do curso: dono + responsavel, sem duplicar;
//  - detalhe do curso: a turma lista as aulas com os professores delas;
//  - calendario: contexto (curso, professor, materiais) e clique NAVEGA para a
//    tela de Aulas com a aula aberta (?aulaId&classeId).
export default async function run(page) {
  const out = { errosConsole: [] };
  page.on('console', (m) => { if (m.type() === 'error') out.errosConsole.push(m.text()); });
  page.on('requestfailed', (r) => out.errosConsole.push('FAILED ' + r.url()));

  await page.goto('http://localhost:4300/login');
  await page.getByPlaceholder('voce@escola.com').fill('admin@classroom.local');
  await page.getByPlaceholder('Sua senha').fill('ClassRoom-Admin-2026!');
  await page.getByRole('button', { name: /entrar/i }).click();
  await page.waitForURL(/app/, { timeout: 15000 }).catch(() => {});

  // ---------- 1) professor co-atuante (nome unico por execucao) ----------
  const sufixo = String(Date.now()).slice(-6);
  const nomeProf = 'Prof Robotica ' + sufixo;
  const dados = await page.evaluate(async (nome) => {
    const H = { 'Content-Type': 'application/json' };
    const login = await (await fetch('/api/auth/login', { method: 'POST', headers: H,
      body: JSON.stringify({ email: 'admin@classroom.local', senha: 'ClassRoom-Admin-2026!' }) })).json();
    const A = { ...H, Authorization: 'Bearer ' + login.token };
    const email = 'prof' + Date.now() + '@qa.local';
    const r = await fetch('/api/usuarios', { method: 'POST', headers: A,
      body: JSON.stringify({ nome, email, senha: 'Professor@123', perfil: 'PROFESSOR' }) });
    const prof = await r.json();
    return { id: prof.id, status: r.status };
  }, nomeProf);
  out.professorCriado = dados.id != null;

  // ---------- 2) curso pela UI com equipe e responsavel ----------
  await page.goto('http://localhost:4300/app/projetos');
  await page.waitForTimeout(2500);
  const nomeCurso = 'Curso CRI006 ' + sufixo;

  await page.getByRole('button', { name: /novo curso/i }).click();
  await page.waitForTimeout(500);
  const digitar = async (sel, t) => { await page.locator(sel).click(); await page.locator(sel).pressSequentially(t); };
  await digitar('#nome', nomeCurso);
  await digitar('#resumo', 'Curso com dois professores e responsavel.');

  const linha = page.locator('.lista-check li', { hasText: nomeProf });
  out.temCoAtuanteNaLista = await linha.count();
  await linha.locator('input[type=checkbox]').check();
  await page.waitForTimeout(400);   // o select de responsavel so ganha a opcao agora

  out.opcoesResponsavel = await page.locator('#responsavel option').allInnerTexts();
  await page.locator('#responsavel').selectOption({ label: nomeProf });
  out.responsavelNoForm = await page.locator('#responsavel').inputValue();

  await page.screenshot({ path: 'scripts/frontend/qa-cri006-form.png' });
  await page.getByRole('button', { name: /criar curso/i }).click();
  await page.waitForTimeout(2500);

  // ---------- 3) API: o que gravou ----------
  out.curso = await page.evaluate(async (nome) => {
    const H = { Authorization: 'Bearer ' + localStorage.getItem('cri.token') };
    const lista = await (await fetch('/api/projetos', { headers: H })).json();
    const p = lista.find((x) => x.nome === nome);
    return p ? {
      id: p.id, responsavelId: p.responsavelId,
      professores: p.professores.map((x) => ({ nome: x.nome, principal: x.principal, responsavel: x.responsavel })),
      distintos: new Set(p.professores.map((x) => x.id)).size,
    } : null;
  }, nomeCurso);

  // ---------- 4) turma + aula dada SO pelo co-atuante ----------
  out.aula = await page.evaluate(async ({ cursoId, profId }) => {
    const H = { 'Content-Type': 'application/json', Authorization: 'Bearer ' + localStorage.getItem('cri.token') };
    const classe = await (await fetch('/api/classes', { method: 'POST', headers: H,
      body: JSON.stringify({ projetoId: cursoId, nome: 'Turma CRI006', ano: '2026', semestre: '1' }) })).json();
    const data = new Date(Date.now() + 3 * 864e5).toISOString().slice(0, 10);
    const r = await fetch('/api/aulas', { method: 'POST', headers: H, body: JSON.stringify({
      classeId: classe.id, titulo: 'Aula de robotica', conteudo: 'So com o co-atuante',
      dataAula: data, estreiaImediata: true, professorIds: [profId],
      materiais: [{ tipo: 'Link', urlExterna: 'https://exemplo.com', titulo: 'Material' }],
    }) });
    const criada = await r.json();
    return { status: r.status, classeId: classe.id, aulaId: criada.id,
      professores: (criada.professores ?? []).map((x) => x.nome) };
  }, { cursoId: out.curso.id, profId: dados.id });

  // ---------- 5) detalhe do curso ----------
  await page.goto('http://localhost:4300/app/projetos');
  await page.waitForTimeout(2500);
  await page.locator('article.curso', { hasText: nomeCurso }).first().click();
  await page.waitForTimeout(1500);
  out.detalheEquipe = (await page.locator('.lista-professores').first().innerText()).split('\n').filter(Boolean);
  out.badgesEquipe = await page.locator('.lista-professores .badge').allInnerTexts();

  await page.locator('.turma', { hasText: 'Turma CRI006' }).click();
  await page.waitForTimeout(1500);
  out.aulasNoDetalhe = await page.locator('.lista-aulas li').allInnerTexts();
  const linkAula = page.locator('.lista-aulas a', { hasText: /Abrir aula/i }).first();
  out.linkAulaCursoExiste = await linkAula.count();
  await page.screenshot({ path: 'scripts/frontend/qa-cri006-detalhe-curso.png', fullPage: true });

  // Navegacao pelo link do detalhe do curso.
  await linkAula.click();
  await page.waitForURL(/\/app\/aulas/, { timeout: 10000 }).catch(() => {});
  await page.waitForTimeout(2200);
  out.linkDoCursoAbriuAula = await page.locator('article.aula.aberta h3').innerText().catch(() => null);

  // ---------- 6) calendario ----------
  await page.goto('http://localhost:4300/app/calendario');
  await page.waitForTimeout(2500);

  const dataAula = new Date(Date.now() + 3 * 864e5);
  const hoje = new Date();
  const proximoMes = () => page.getByRole('button', { name: /proximo mes/i }).click();
  if (dataAula.getMonth() !== hoje.getMonth() || dataAula.getFullYear() !== hoje.getFullYear()) {
    await proximoMes(); await page.waitForTimeout(1200);
  }

  const evento = page.locator('button.evento', { hasText: 'Aula de robotica' }).first();
  out.eventoNoCalendario = await evento.count();
  if (out.eventoNoCalendario) {
    // Contexto no tooltip e na lista do dia.
    out.tooltipEvento = await evento.getAttribute('title');
    const dia = dataAula.getDate();
    await page.locator(`.celula:not(.fora) .numero`, { hasText: new RegExp(`^${dia}$`) }).first().click();
    await page.waitForTimeout(700);
    out.listaDoDia = (await page.locator('.lista').first().innerText()).split('\n').filter(Boolean);
    await page.screenshot({ path: 'scripts/frontend/qa-cri006-calendario.png', fullPage: true });

    // Clique no evento navega para a aula aberta.
    await evento.click();
    await page.waitForURL(/\/app\/aulas/, { timeout: 10000 }).catch(() => {});
    await page.waitForTimeout(2200);
    out.calendarioNavegou = page.url().includes('/app/aulas') && page.url().includes('aulaId=');
    out.aulaAbertaPeloCalendario = await page.locator('article.aula.aberta h3').innerText().catch(() => null);
    out.professoresNaAula = (await page.locator('.professores-card').first().innerText().catch(() => '')).split('\n').filter(Boolean);
    await page.screenshot({ path: 'scripts/frontend/qa-cri006-aula-aberta.png', fullPage: true });
  }

  return out;
}
