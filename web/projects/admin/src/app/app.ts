import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';

/** Admin web app (PRD §11.6): sign-in, then the dashboard, question bank and review queue. */
@Component({
  selector: 'adm-root',
  imports: [RouterOutlet],
  template: `<router-outlet />`,
})
export class App {}
