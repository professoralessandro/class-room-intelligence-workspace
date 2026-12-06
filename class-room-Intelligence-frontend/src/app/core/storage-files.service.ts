import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable, from, map, switchMap } from 'rxjs';
import { environment } from '../../environments/environment';

export interface StoredImageReference {
  id: string;
  url: string;
}

interface StorageUploadResponse {
  jsonObject?: unknown;
  JsonObject?: unknown;
}

/**
 * Cliente da **Storage API existente** (`chatbot-conversacional-storage`).
 *
 * Regra do projeto: nenhum arquivo e gravado no backend do class-room. Foto de
 * perfil, PDF e imagem de aula vao para a Storage API e o dominio guarda so o
 * `fileId` (RN07).
 *
 * O contrato e o mesmo do balcao-Intelligence:
 *   POST /api/StorageFile/post-profile-image  -> { jsonObject: "{\"fileId\":\"...\"}" }
 *   GET  /api/StorageFile/public/{fileId}     -> bytes (AllowAnonymous)
 *
 * A resposta vem com `jsonObject` SERIALIZADO COMO STRING (nao objeto). O
 * parse abaixo trata os dois casos -- presuma string e a integracao funciona.
 */
@Injectable({ providedIn: 'root' })
export class StorageFilesService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.storageApiUrl.replace(/\/$/, '')}/api/StorageFile`;

  /**
   * A coluna `title` da Storage API e varchar(50): um nome de arquivo comum
   * estoura e a gravacao falha com "value too long for type character
   * varying(50)". Truncamos antes de enviar -- o nome e so um rotulo.
   */
  private static readonly maxTitleLength = 50;

  private safeTitle(title: string): string {
    const limpo = (title ?? '').trim();
    return limpo.length > StorageFilesService.maxTitleLength
      ? limpo.slice(0, StorageFilesService.maxTitleLength)
      : limpo;
  }

  uploadFile(file: File, title: string, description = ''): Observable<StoredImageReference> {
    return from(this.readAsDataUrl(file)).pipe(
      switchMap((profileImage) =>
        this.http.post<StorageUploadResponse>(`${this.baseUrl}/post-profile-image`, {
          profileImage,
          title: this.safeTitle(title),
          description,
          mainFile: true,
          public: true,                        // sem `public: true` a rota /public/ da 404
          externalReferenceId: crypto.randomUUID(),
        }),
      ),
      map((response) => this.toReference(response)),
    );
  }

  /** URL publica para <img>, <iframe> de PDF e player de video. */
  publicFileUrl(fileId: string): string {
    return new URL(`${this.baseUrl}/public/${encodeURIComponent(fileId)}`, window.location.origin).toString();
  }

  private readAsDataUrl(file: File): Promise<string> {
    return new Promise((resolve, reject) => {
      const reader = new FileReader();
      reader.onload = () =>
        typeof reader.result === 'string' ? resolve(reader.result) : reject(new Error('Nao foi possivel ler o arquivo.'));
      reader.onerror = () => reject(reader.error ?? new Error('Nao foi possivel ler o arquivo.'));
      reader.readAsDataURL(file);
    });
  }

  private toReference(response: StorageUploadResponse): StoredImageReference {
    const raw = response.jsonObject ?? response.JsonObject;
    const result: unknown = typeof raw === 'string' ? JSON.parse(raw) : raw;
    if (typeof result !== 'object' || result === null) throw new Error('A Storage API retornou uma resposta invalida.');

    const data = result as Record<string, unknown>;
    const id = data['fileId'] ?? data['FileId'] ?? data['storageFileId'] ?? data['StorageFileId'];
    if (typeof id !== 'string' || !id) throw new Error('A Storage API nao retornou o identificador do arquivo.');

    return { id, url: this.publicFileUrl(id) };
  }
}
