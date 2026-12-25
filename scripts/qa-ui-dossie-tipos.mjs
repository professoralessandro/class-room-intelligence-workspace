// QA visual CRI-012 (menu Dossie generico + tipo de dossie no Novo dossie).
// Uso: node <skill>/browser.mjs http://127.0.0.1:4210/login --script ./qa-ui-dossie-tipos.mjs
// Requer env: QA_EMAIL, QA_SENHA (admin) e QA_ALUNO (nome do aluno de teste, ex.: "Aluno QA").
import { readFileSync } from 'node:fs';

export default async function run(page, ui) {
  const out = {};
  const email = process.env.QA_EMAIL;
  const senha = process.env.QA_SENHA;
  const alunoNome = process.env.QA_ALUNO || 'Aluno QA';

  // ---- login ----
  await page.waitForSelector('input[type=email], input[name=email], #email', { timeout: 20000 });
  await page.fill('input[type=email], input[name=email], #email', email);
  await page.fill('input[type=password], #senha', senha);
  await page.click('button[type=submit]');
  await page.waitForURL(/\/app\//, { timeout: 20000 }).catch(() => {});
  await page.waitForTimeout(600);

  // ---- menu lateral: o item deve se chamar "Dossie" (sem "vocal") ----
  const navText = await page.locator('nav').innerText().catch(() => '');
  out.menuTemDossie = /(^|\n)\s*Dossie\s*(\n|$)/.test(navText);
  out.menuTemDossieVocal = /Dossie vocal/i.test(navText);
  out.menuTexto = navText.replace(/\s+/g, ' ').trim().slice(0, 200);

  // ---- abre a tela pelo menu ----
  await page.locator('nav a', { hasText: /^\s*Dossie\s*$/ }).first().click();
  await page.waitForSelector('h1', { timeout: 15000 });
  await page.waitForTimeout(500);
  out.titulo = (await page.locator('h1').first().innerText()).trim();

  // ---- abre "Novo dossie" ----
  await page.getByRole('button', { name: /Novo dossie/i }).click();
  await page.waitForSelector('#aluno-novo', { timeout: 15000 });
  await page.waitForTimeout(400);

  // lista de alunos: escolhe o aluno QA
  const options = await page.locator('#aluno-novo option').allInnerTexts();
  const alvo = options.find((t) => t.includes(alunoNome));
  out.alunoQaEncontrado = !!alvo;
  out.opcoesAlunoQtd = options.length - 1;
  if (!alvo) return out;

  const valor = await page.locator('#aluno-novo option', { hasText: alvo }).first().getAttribute('value');
  await page.selectOption('#aluno-novo', valor);
  await page.waitForTimeout(1200); // busca a disponibilidade na API

  // ---- opcao de tipo de dossie ----
  const opcoes = page.locator('.opcao-dossie');
  out.qtdOpcoesTipo = await opcoes.count();
  const textos = [];
  for (let i = 0; i < out.qtdOpcoesTipo; i++) textos.push((await opcoes.nth(i).innerText()).replace(/\s+/g, ' ').trim());
  out.opcoesTipoTexto = textos;
  // Se o aluno tem so um dossie disponivel, ele ja vem marcado.
  out.marcada = await page.locator('.opcao-dossie.marcada').count();
  out.radioChecked = await page.locator('.opcao-dossie input[type=radio]:checked').count();

  return out;
}
