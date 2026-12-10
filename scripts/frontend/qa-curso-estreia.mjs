// E2E da feature CRI-005 "Melhorias na adicao do curso":
//  - curso com data de inicio/fim;
//  - categoria por SELECT (tipos conhecidos);
//  - aula com estreia imediata e aula agendada (o aluno nao ve a agendada).
export default async function run(page) {
  const out = {};
  const API = '/api';
  const erro = [];

  page.on('console', (m) => { if (m.type() === 'error') erro.push(m.text()); });
  page.on('requestfailed', (r) => erro.push('FAILED ' + r.url()));

  // ---------- login ----------
  await page.goto('http://localhost:4300/login');
  await page.getByPlaceholder('voce@escola.com').fill('admin@classroom.local');
  await page.getByPlaceholder('Sua senha').fill('ClassRoom-Admin-2026!');
  await page.getByRole('button', { name: /entrar/i }).click();
  await page.waitForURL(/app/, { timeout: 15000 }).catch(() => { });

  // ---------- curso pela UI ----------
  await page.goto('http://localhost:4300/app/projetos');
  await page.waitForTimeout(2500);

  const nome = 'Curso CRI005 ' + Date.now().toString().slice(-6);
  await page.getByRole('button', { name: /novo curso/i }).click();
  await page.waitForTimeout(500);

  const digitar = async (sel, texto) => { await page.locator(sel).click(); await page.locator(sel).pressSequentially(texto); };
  await digitar('#nome', nome);
  await digitar('#resumo', 'Curso com periodo e categoria do select.');
  await digitar('#desc', 'Descricao completa.');

  // O select de categoria: confere as opcoes e escolhe "Programacao".
  const select = page.locator('#categoria');
  out.selectExiste = await select.count();
  if (out.selectExiste) {
    out.opcoes = await select.locator('option').allInnerTexts();
    await select.selectOption({ label: 'Programacao' });
  } else {
    await digitar('#categoria', 'Programacao');
  }

  await digitar('#carga', '30');
  await page.locator('#data-inicio').fill('2026-03-02');
  await page.locator('#data-fim').fill('2026-12-18');

  await page.screenshot({ path: 'scripts/frontend/qa-curso-form.png' });
  await page.getByRole('button', { name: /criar curso/i }).click();
  await page.waitForTimeout(2500);

  // ---------- vitrine: periodo no card ----------
  const card = page.locator('article.curso', { hasText: nome }).first();
  out.cardExiste = await card.count();
  if (out.cardExiste) {
    out.cardPeriodo = await card.locator('.periodo').innerText().catch(() => null);
    out.cardCategoria = await card.locator('.selo-categoria').innerText().catch(() => null);
  }
  await page.screenshot({ path: 'scripts/frontend/qa-curso-vitrine.png', fullPage: true });

  // Filtra pela categoria escolhida.
  const chip = page.locator('.chip', { hasText: /^Programacao$/i }).first();
  if (await chip.count()) {
    await chip.click();
    await page.waitForTimeout(1200);
    out.cardsNaCategoria = await page.locator('article.curso').count();
    out.cursoNaCategoria = await page.locator('article.curso', { hasText: nome }).count();
  }

  // ---------- API: confere o que gravou ----------
  out.apiCurso = await page.evaluate(async (nomeCurso) => {
    const token = localStorage.getItem('cri.token');
    const headers = { Authorization: 'Bearer ' + token };
    const lista = await (await fetch('/api/projetos', { headers })).json();
    const p = lista.find((x) => x.nome === nomeCurso);
    return p ? { dataInicio: p.dataInicio, dataFim: p.dataFim, categoria: p.categoria } : null;
  }, nome);

  // ---------- aula agendada (pela API, como o formulario monta) ----------
  // Precisa de uma turma no curso; usa a classe existente do primeiro projeto
  // se este nao tiver. Cria a turma pelo endpoint para o teste ser autonomo.
  out.aulas = await page.evaluate(async (nomeCurso) => {
    const token = localStorage.getItem('cri.token');
    const H = { 'Content-Type': 'application/json', Authorization: 'Bearer ' + token };
    const projetos = await (await fetch('/api/projetos', { headers: H })).json();
    const p = projetos.find((x) => x.nome === nomeCurso);
    if (!p) return { erro: 'curso nao encontrado' };

    let classes = await (await fetch('/api/classes?projetoId=' + p.id, { headers: H })).json();
    if (!classes.length) {
      classes = [await (await fetch('/api/classes', {
        method: 'POST', headers: H,
        body: JSON.stringify({ projetoId: p.id, nome: 'Turma QA', ano: '2026', semestre: '1' })
      })).json()];
    }
    const classeId = classes[0].id;
    const base = { classeId, conteudo: 'C', alunosDestinatarios: [], materiais: [] };

    const futura = new Date(Date.now() + 5 * 864e5).toISOString().slice(0, 10);
    const r1 = await fetch('/api/aulas', {
      method: 'POST', headers: H,
      body: JSON.stringify({
        ...base, titulo: 'Aula agendada ' + Date.now(), dataAula: futura,
        estreiaImediata: false, dataEstreia: futura
      })
    });
    const agendada = await r1.json();

    const r2 = await fetch('/api/aulas', {
      method: 'POST', headers: H,
      body: JSON.stringify({
        ...base, titulo: 'Aula imediata ' + Date.now(),
        dataAula: new Date(Date.now() + 6 * 864e5).toISOString().slice(0, 10), estreiaImediata: true
      })
    });
    const imediata = await r2.json();

    // Contradicao: imediata + data -> 400.
    const r3 = await fetch('/api/aulas', {
      method: 'POST', headers: H,
      body: JSON.stringify({
        ...base, titulo: 'Conflito', dataAula: new Date(Date.now() + 7 * 864e5).toISOString().slice(0, 10),
        estreiaImediata: true, dataEstreia: futura
      })
    });

    return {
      agendada: { status: r1.status, estreiaImediata: agendada.estreiaImediata, dataEstreia: agendada.dataEstreia },
      imediata: { status: r2.status, estreiaImediata: imediata.estreiaImediata, dataEstreia: imediata.dataEstreia },
      conflitoStatus: r3.status,
      agendadaId: agendada.id,
    };
  }, nome);

  // ---------- tela de Aulas: opcao de estreia no formulario ----------
  await page.goto('http://localhost:4300/app/aulas');
  await page.waitForTimeout(2500);
  const nova = page.getByRole('button', { name: /nova aula/i });
  if (await nova.count()) {
    await nova.click();
    await page.waitForTimeout(500);
    out.campoEstreia = await page.locator('#estreia').count();
    out.opcoesEstreia = out.campoEstreia ? await page.locator('#estreia option').allInnerTexts() : [];
    await page.locator('#estreia').selectOption('data');
    await page.waitForTimeout(300);
    out.campoDataEstreia = await page.locator('#data-estreia').count();
    await page.screenshot({ path: 'scripts/frontend/qa-aula-estreia.png' });
  }

  out.consoleErrors = erro;
  return out;
}
