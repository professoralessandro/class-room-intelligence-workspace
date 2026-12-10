// E2E da feature CRI-010 "Dashboard do professor e do ADMIN".
// 1) ADMIN: confere KPIs da escola, decisoes, barras e ultimas escritas;
// 2) PROFESSOR: entra com um professor (co-atuante) e confere que os numeros
//    sao SO dos cursos dele (sem o bloco "Visao da escola").
export default async function run(page) {
  const out = { errosConsole: [] };
  page.on('console', (m) => { if (m.type() === 'error') out.errosConsole.push(m.text()); });
  page.on('requestfailed', (r) => out.errosConsole.push('FAILED ' + r.url()));

  const BASE = 'http://localhost:4300';
  const texto = (sel) => page.locator(sel).allInnerTexts();

  // ---------- ADMIN ----------
  await page.goto(BASE + '/login');
  await page.getByPlaceholder('voce@escola.com').fill('admin@classroom.local');
  await page.getByPlaceholder('Sua senha').fill('ClassRoom-Admin-2026!');
  await page.getByRole('button', { name: /entrar/i }).click();
  await page.waitForURL(/app/, { timeout: 15000 }).catch(() => { });

  await page.goto(BASE + '/app/dashboard');
  await page.waitForTimeout(2500);

  out.admin = {
    escopo: await page.locator('.eyebrow').first().innerText(),
    temDecisoes: await page.locator('.decisao').count(),
    temVisaoEscola: await page.locator('text=Visao da escola').count(),
    kpisProfessor: (await texto('.kpis .kpi')).slice(0, 6),
    kpisEscola: await texto('.escola .kpis:not(.destaque) .kpi'),
    cursosEmRisco: await page.locator('.ranking li').count(),
    barras: await page.locator('.barras li').count(),
  };

  // Defeitos de LAYOUT que a imagem mostrou: titulo e subtitulo colados
  // ("Aula com VideosCurso") e cards de secao em branco. Medidos no DOM, nao
  // "olhando": um span que nao esta em block fica na mesma linha do strong.
  out.layout = await page.evaluate(() => {
    const colados = [...document.querySelectorAll('.lista .grow, .ranking .grow')]
      .filter((g) => {
        const st = g.querySelector('strong'), sp = g.querySelector('span');
        if (!st || !sp) return false;
        const a = st.getBoundingClientRect(), b = sp.getBoundingClientRect();
        return Math.abs(a.top - b.top) < 4;   // mesma linha = colado
      })
      .map((g) => g.textContent.trim().slice(0, 60));

    const secaoVazia = [...document.querySelectorAll('.duas-colunas > .card')]
      .filter((c) => !c.querySelector('ul li, p, .vazio') && c.textContent.trim().length < 80)
      .map((c) => c.querySelector('h3')?.textContent?.trim() ?? '(sem titulo)');

    return { colados, secaoVazia };
  });
  await page.screenshot({ path: 'scripts/frontend/qa-cri010-admin.png', fullPage: true });

  // Compara um KPI da tela com a API (o numero nao pode divergir do servidor).
  out.adminApi = await page.evaluate(async () => {
    const t = localStorage.getItem('cri.token');
    const d = await (await fetch('/api/dashboard', { headers: { Authorization: 'Bearer ' + t } })).json();
    return {
      professores: d.escola?.professores, alunos: d.escola?.alunos, cursos: d.escola?.quantidadeCursos,
      decisoes: d.escola?.decisoes?.length, escritasHoje: d.escola?.escritasHoje,
      conclusao: d.escola?.conclusao, media: d.escola?.mediaAvaliacao,
      aulasPorProfessor: d.escola?.aulasPorProfessor
    };
  });

  // O KPI da tela tem de mostrar o MESMO numero da API (sem divergir).
  out.kpiBateComApi = await page.evaluate((api) => {
    const cards = [...document.querySelectorAll('.kpis .kpi')];
    const num = (rotulo) => cards.find((c) => c.textContent.includes(rotulo))?.querySelector('strong')?.textContent?.trim();
    return {
      professoresNaTela: num('Professores'), professoresApi: String(api.professores),
      alunosNaTela: num('Alunos'), alunosApi: String(api.alunos),
      cursosNaTela: num('Cursos'), cursosApi: String(api.cursos)
    };
  }, out.adminApi);

  out.taxaConclusao = (await texto('.escola .kpis.destaque .kpi'))
    .find((t) => t.includes('Conclusao geral')) ?? null;

  // ---------- PROFESSOR ----------
  // Cria um professor novo (sem curso) para provar que o escopo zera os numeros.
  const email = 'prof' + Date.now() + '@qa.local';
  await page.evaluate(async (email) => {
    const t = localStorage.getItem('cri.token');
    const H = { 'Content-Type': 'application/json', Authorization: 'Bearer ' + t };
    await fetch('/api/usuarios', {
      method: 'POST', headers: H,
      body: JSON.stringify({ nome: 'Professor Dashboard', email, senha: 'Professor@123', perfil: 'PROFESSOR' })
    });
  }, email);

  await page.evaluate(() => localStorage.clear());
  await page.goto(BASE + '/login');
  await page.getByPlaceholder('voce@escola.com').fill(email);
  await page.getByPlaceholder('Sua senha').fill('Professor@123');
  await page.getByRole('button', { name: /entrar/i }).click();
  await page.waitForURL(/app/, { timeout: 15000 }).catch(() => { });

  await page.goto(BASE + '/app/dashboard');
  await page.waitForTimeout(2500);

  out.professor = {
    escopo: await page.locator('.eyebrow').first().innerText(),
    temVisaoEscola: await page.locator('text=Visao da escola').count(),
    temMenuEscola: await page.locator('.escola').count(),
    kpis: await texto('.kpis .kpi'),
    vazio: await page.locator('.vazio').allInnerTexts(),
  };
  await page.screenshot({ path: 'scripts/frontend/qa-cri010-professor.png', fullPage: true });

  // ---------- menu: o link Dashboard existe para professor e admin ----------
  out.menuDashboard = await page.locator('a', { hasText: 'Dashboard' }).count();

  return out;
}
