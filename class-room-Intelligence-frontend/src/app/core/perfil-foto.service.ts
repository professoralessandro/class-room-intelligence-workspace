import { inject, Injectable, signal } from '@angular/core';
import { ApiService } from './api.service';
import { StorageFilesService } from './storage-files.service';

/**
 * Foto de perfil do usuario LOGADO.
 *
 * Vive num signal compartilhado para que o cabecalho (shell) e as telas vejam
 * a mesma foto: subir uma nova em qualquer lugar atualiza o avatar sem reload.
 * A foto em si fica na Storage API; aqui so guardamos o fileId.
 */
@Injectable({ providedIn: 'root' })
export class PerfilFotoService {
  private readonly api = inject(ApiService);
  private readonly storage = inject(StorageFilesService);

  /** fileId da foto do usuario logado (null = sem foto). */
  private readonly _fileId = signal<string | null>(null);
  /** sinal publico derivado: a URL pronta para <img>. */
  readonly fotoUrl = signal<string | null>(null);

  /** Carrega o perfil uma vez e publica a URL da foto. */
  carregar(): void {
    this.api.obterMeuPerfil().subscribe({
      next: (p) => this.definir(p.fotoFileId),
      error: () => { /* sem perfil nao quebra a tela */ },
    });
  }

  /** Registra um novo fileId (apos upload/salvamento) e publica a URL. */
  definir(fileId: string | null | undefined): void {
    const id = fileId ?? null;
    this._fileId.set(id);
    this.fotoUrl.set(id ? this.storage.publicFileUrl(id) : null);
  }

  fileId(): string | null {
    return this._fileId();
  }
}
