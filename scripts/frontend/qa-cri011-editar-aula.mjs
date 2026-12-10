// E2E da feature CRI-011 "editar aulas".
//
// 1) PROFESSOR A cria o curso dele com 1 aula e edita pela TELA (botao Editar):
//    confere que o formulario vem preenchido, o titulo muda e a turma nao muda.
// 2) PROFESSOR B tenta editar a aula do A: API responde 403 e a tela nao mostra
//    o botao Editar (a aula nem aparece na lista dele).
// 3) ADMIN edita a aula do professor A e a alteracao vale (200).
export default async function run(page) {
  const out = { errosConsole: [] };
  page.on('console', (m) => { if (m.type() === 'error') out.errosConsole.push(m.text()); });
  page.on('requestfailed', (r) => out.errosConsole.push('FAILED ' + r.url()));

  const BASE = 'http://localhost:4300';
  const login = async (email, senha) => {
    await page.evaluate(() => localStorage.clear());
    await page.goto(BASE + '/login');
    await page.getByPlaceholder('voce@escola.com').fill(email);
    await page.getByPlaceholder('Sua senha').fill(senha);
    await page.getByRole('button', { name: /entrar/i }).click();
    await page.waitForURL(/app/, { timeout: 15000 }).catch(() => { });
  };
  const digitar = async (sel, t) => { await page.locator(sel).click(); await page.locator(sel).fill(''); await page.locator(sel).pressSequentially(t); };

  // ---------- preparo pelo ADMIN (dois professores, cada um com curso/aula) ----------
  await login('admin@classroom.local', 'ClassRoom-Admin-2026!');
  const prep = await page.evaluate(async () => {
    const H = { 'Content-Type': 'application/json' };
    const l = await (await fetch('/api/auth/login', {
      method: 'POST', headers: H,
      body: JSON.stringify({ email: 'admin@classroom.local', senha: 'ClassRoom-Admin-2026!' })
    })).json();
    const A = { ...H, Authorization: 'Bearer ' + l.token };
    const suf = String(Date.now()).slice(-6);

    const criarProf = async (nome) => {
      const email = 'prof' + nome.replace(/\W/g, '') + suf + '@qa.local';
      const p = await (await fetch('/api/usuarios', {
        method: 'POST', headers: A, body: JSON.stringify({
          nome: `${nome} ${suf}`, email, senha: 'Professor@123', perfil: 'PROFESSOR'
        })
      })).json();
      return { id: p.id, email };
    };

    const profA = await criarProf('Professor A');
    const profB = await criarProf('Professor B');

    // Curso/turma/aula do PROFESSOR A (dono).
    const projetoA = await (await fetch('/api/projetos', {
      method: 'POST', headers: A, body: JSON.stringify({
        nome: 'Curso Editavel ' + suf, professorIds: [profA.id]
      })
    })).json();
    const classeA = await (await fetch('/api/classes', {
      method: 'POST', headers: A, body: JSON.stringify({
        projetoId: projetoA.id, nome: 'Turma Editavel', ano: '2026', semestre: '1'
      })
    })).json();
    const dataA = new Date(Date.now() + 3 * 864e5).toISOString().slice(0, 10);
    const aulaA = await (await fetch('/api/aulas', {
      method: 'POST', headers: A, body: JSON.stringify({
        classeId: classeA.id, titulo: 'Aula original', conteudo: 'Conteudo original',
        dataAula: dataA, estreiaImediata: true,
        materiais: [{ tipo: 'Link', urlExterna: 'https://exemplo.com', titulo: 'Material original' }],
      })
    })).json();

    return { suf, profA, profB, classeA, aulaA };
  });
  out.preparo = { profA: prep.profA.email, profB: prep.profB.email, aulaA: prep.aulaA?.id };

  // ---------- 1) PROFESSOR A edita pela TELA ----------
  await login(prep.profA.email, 'Professor@123');
  await page.goto(BASE + '/app/aulas');
  await page.waitForTimeout(2200);

  const card = page.locator('article.aula', { hasText: 'Aula original' }).first();
  out.profATemCard = await card.count();
  out.profATemBotaoEditar = await card.getByRole('button', { name: /editar/i }).count();

  await card.getByRole('button', { name: /editar/i }).click();
  await page.waitForTimeout(900);
  out.formulario = {
    tituloDrawer: await page.locator('#titulo-aula').innerText(),
    tituloPreenchido: await page.locator('#titulo').inputValue(),
    conteudoPreenchido: await page.locator('#conteudo').inputValue(),
    dataPreenchida: await page.locator('#data').inputValue(),
    turmaDesabilitada: await page.locator('#turma').isDisabled(),
    turmaEscolhida: await page.locator('#turma').inputValue(),
    outrasTurmasDesabilitadas: await page.evaluate(() => {
      const s = document.querySelector('#turma');
      const sel = s.value;
      return [...s.options].filter((o) => o.value !== sel).every((o) => o.disabled);
    }),
    materiaisCarregados: await page.locator('.lista-materiais li').count(),
    botao: await page.locator('aside.drawer button[type=submit]').innerText(),
  };
  await page.screenshot({ path: 'scripts/frontend/qa-cri011-editar.png' });

  await digitar('#titulo', 'Aula editada pelo professor');
  await digitar('#conteudo', 'Conteudo atualizado na edicao');
  await page.locator('aside.drawer button[type=submit]').click();
  await page.waitForTimeout(2200);

  out.aposEdicao = {
    aviso: await page.locator('.alert-ok').first().innerText().catch(() => null),
    cardEditado: await page.locator('article.aula', { hasText: 'Aula editada pelo professor' }).count(),
    cardOriginal: await page.locator('article.aula', { hasText: 'Aula original' }).count(),
  };

  // API: confirma a gravação e que a turma/material continuam.
  out.apiProfessor = await page.evaluate(async (aulaId) => {
    const t = localStorage.getItem('cri.token');
    const a = await (await fetch('/api/aulas/' + aulaId, { headers: { Authorization: 'Bearer ' + t } })).json();
    return { titulo: a.titulo, classeId: a.classeId, materiais: (a.materiais ?? []).length };
  }, prep.aulaA.id);

  // ---------- 2) PROFESSOR B: nao ve a aula e a API recusa ----------
  await login(prep.profB.email, 'Professor@123');
  out.profB = await page.evaluate(async (aulaId) => {
    const t = localStorage.getItem('cri.token');
    const H = { 'Content-Type': 'application/json', Authorization: 'Bearer ' + t };
    const lista = await (await fetch('/api/aulas', { headers: H })).json();
    const put = await fetch('/api/aulas/' + aulaId, {
      method: 'PUT', headers: H, body: JSON.stringify({
        classeId: lista[0]?.classeId ?? '00000000-0000-0000-0000-000000000000',
        titulo: 'Invasao', conteudo: 'x', dataAula: new Date().toISOString().slice(0, 10), estreiaImediata: true
      })
    });
    return { aulasVisiveis: lista.length, statusEdicaoDaAulaAlheia: put.status };
  }, prep.aulaA.id);

  // ---------- 3) ADMIN edita a aula do professor A ----------
  await login('admin@classroom.local', 'ClassRoom-Admin-2026!');
  out.admin = await page.evaluate(async (aulaId) => {
    const t = localStorage.getItem('cri.token');
    const H = { 'Content-Type': 'application/json', Authorization: 'Bearer ' + t };
    const atual = await (await fetch('/api/aulas/' + aulaId, { headers: H })).json();
    const put = await fetch('/api/aulas/' + aulaId, {
      method: 'PUT', headers: H, body: JSON.stringify({
        classeId: atual.classeId, titulo: 'Aula ajustada pelo ADMIN', conteudo: atual.conteudo,
        dataAula: atual.dataAula.slice(0, 10), estreiaImediata: true,
        materiais: atual.materiais.map((m) => ({ tipo: m.tipo, urlExterna: m.urlExterna, arquivoFileId: m.arquivoFileId, titulo: m.titulo })),
      })
    });
    const depois = await put.json();
    return { status: put.status, titulo: depois.titulo };
  }, prep.aulaA.id);

  return out;
}
