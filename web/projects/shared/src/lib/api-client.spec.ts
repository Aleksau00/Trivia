import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Api, getTopics, provideApiConfiguration, TopicDto } from '../public-api';

describe('generated API client', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideApiConfiguration('http://api.test'),
      ],
    });
  });

  it('calls GET /api/topics on the configured root URL', async () => {
    const api = TestBed.inject(Api);
    const http = TestBed.inject(HttpTestingController);
    const topics: TopicDto[] = [{ id: 1, slug: 'science', name: 'Science', accentColor: '#2F80ED' }];

    const result = api.invoke(getTopics);
    http.expectOne('http://api.test/api/topics').flush(topics);

    expect(await result).toEqual(topics);
    http.verify();
  });
});
